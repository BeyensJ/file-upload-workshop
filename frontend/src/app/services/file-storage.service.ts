import {
  HttpBackend,
  HttpClient,
  HttpEventType,
  HttpHeaders,
  HttpRequest,
  HttpResponse,
} from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, concat, filter, map, of, switchMap } from 'rxjs';
import {
  GetDownloadUrlResponse,
  InitiateUploadResponse,
  ListFilesResponse,
  StoredFileDto,
  UploadProgressEvent,
} from '../models/file-storage.models';

@Injectable({ providedIn: 'root' })
export class FileStorageService {
  private readonly apiBaseUrl = 'http://localhost:5000/api';

  // Standard HttpClient (passes through simulatedAuthInterceptor for C# API calls)
  private readonly apiHttp = inject(HttpClient);

  // Raw HttpClient bypassing interceptors so Authorization: Bearer is NOT sent to MinIO/S3!
  private readonly rawS3Http = new HttpClient(inject(HttpBackend));

  listFiles(): Observable<ListFilesResponse> {
    return this.apiHttp.get<ListFilesResponse>(`${this.apiBaseUrl}/files`);
  }

  /**
   * Slice 1: Multipart upload proxied through the C# API (`POST /api/files/stream`).
   */
  uploadViaServerStream(file: File): Observable<UploadProgressEvent> {
    const formData = new FormData();
    formData.append('file', file, file.name);

    const req = new HttpRequest('POST', `${this.apiBaseUrl}/files/stream`, formData, {
      reportProgress: true,
    });

    return this.apiHttp.request<StoredFileDto>(req).pipe(
      filter(
        (event) =>
          event.type === HttpEventType.UploadProgress || event.type === HttpEventType.Response
      ),
      map((event): UploadProgressEvent => {
        if (event.type === HttpEventType.UploadProgress) {
          const total = event.total ?? file.size;
          const percent = total > 0 ? Math.round((100 * event.loaded) / total) : 0;
          return { phase: 'uploading', percent };
        }
        return {
          phase: 'completed',
          percent: 100,
          file: event instanceof HttpResponse ? (event.body ?? undefined) : undefined,
        };
      })
    );
  }

  /**
   * Slice 2: Claim-Check Pattern (3-step Presigned S3 Upload)
   * 1. POST /api/files/presigned/initiate -> PendingUpload aggregate + Presigned PUT URL
   * 2. Direct HTTP PUT binary payload to MinIO S3 (with live byte progress)
   * 3. POST /api/files/{id}/confirm -> HeadObject verification + Available transition
   */
  uploadViaPresignedUrl(file: File): Observable<UploadProgressEvent> {
    const initiate$ = this.apiHttp.post<InitiateUploadResponse>(
      `${this.apiBaseUrl}/files/presigned/initiate`,
      {
        fileName: file.name,
        contentType: file.type || 'application/octet-stream',
        sizeBytes: file.size,
      }
    );

    return concat(
      of<UploadProgressEvent>({ phase: 'initiating', percent: 0 }),
      initiate$.pipe(
        switchMap((initRes) => {
          const putReq = new HttpRequest('PUT', initRes.uploadUrl, file, {
            headers: new HttpHeaders({
              'Content-Type': file.type || 'application/octet-stream',
            }),
            reportProgress: true,
          });

          return this.rawS3Http.request(putReq).pipe(
            filter(
              (event) =>
                event.type === HttpEventType.UploadProgress ||
                event.type === HttpEventType.Response
            ),
            switchMap((event): Observable<UploadProgressEvent> => {
              if (event.type === HttpEventType.UploadProgress) {
                const total = event.total ?? file.size;
                const percent = total > 0 ? Math.round((100 * event.loaded) / total) : 0;
                return of({ phase: 'uploading', percent });
              }

              // Step 3: S3 PUT finished (200 OK) -> Confirm with C# Domain API
              return concat(
                of<UploadProgressEvent>({ phase: 'confirming', percent: 100 }),
                this.apiHttp
                  .post<StoredFileDto>(`${this.apiBaseUrl}/files/${initRes.fileId}/confirm`, {})
                  .pipe(
                    map(
                      (confirmedFile): UploadProgressEvent => ({
                        phase: 'completed',
                        percent: 100,
                        file: confirmedFile,
                      })
                    )
                  )
              );
            })
          );
        })
      )
    );
  }

  getPresignedDownloadUrl(fileId: string): Observable<GetDownloadUrlResponse> {
    return this.apiHttp.get<GetDownloadUrlResponse>(
      `${this.apiBaseUrl}/files/${fileId}/download-url`
    );
  }

  getStreamDownloadUrl(fileId: string): string {
    return `${this.apiBaseUrl}/files/${fileId}/stream`;
  }

  deleteFile(fileId: string): Observable<void> {
    return this.apiHttp.delete<void>(`${this.apiBaseUrl}/files/${fileId}`);
  }
}
