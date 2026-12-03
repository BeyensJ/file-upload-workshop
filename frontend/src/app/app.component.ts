import { CommonModule, DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import {
  StoredFileDto,
  UploadMode,
  UploadProgressEvent,
} from './models/file-storage.models';
import { FileStorageService } from './services/file-storage.service';

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [CommonModule, DatePipe],
  templateUrl: './app.component.html',
  styleUrl: './app.component.css',
})
export class AppComponent implements OnInit {
  private readonly storageService = inject(FileStorageService);

  readonly files = signal<StoredFileDto[]>([]);
  readonly allowedTypes = signal<string[]>([]);
  readonly maxFileSizeMb = signal<number>(100);

  readonly uploadMode = signal<UploadMode>('presigned');
  readonly isDragging = signal(false);
  readonly isLoading = signal(false);

  readonly activeUpload = signal<UploadProgressEvent | null>(null);
  readonly uploadingFileName = signal<string | null>(null);
  readonly errorBanner = signal<{ code: string; message: string } | null>(null);

  readonly phaseLabel = computed(() => {
    const state = this.activeUpload();
    if (!state) return '';
    switch (state.phase) {
      case 'initiating':
        return 'Step 1/3: Reserving PendingUpload aggregate & Presigned PUT URL...';
      case 'uploading':
        return this.uploadMode() === 'presigned'
          ? `Step 2/3: Uploading bytes directly to MinIO S3 (${state.percent}%)...`
          : `Streaming multipart bytes through C# API (${state.percent}%)...`;
      case 'confirming':
        return 'Step 3/3: Verifying S3 HeadObject metadata & confirming aggregate...';
      case 'completed':
        return 'Upload completed!';
    }
  });

  ngOnInit(): void {
    this.refreshFiles();
  }

  refreshFiles(): void {
    this.isLoading.set(true);
    this.storageService.listFiles().subscribe({
      next: (res) => {
        this.files.set(res.files);
        this.allowedTypes.set(res.allowedContentTypes);
        this.maxFileSizeMb.set(Math.round(res.maxFileSizeBytes / (1024 * 1024)));
        this.isLoading.set(false);
      },
      error: (err) => {
        this.isLoading.set(false);
        this.handleError(err);
      },
    });
  }

  setMode(mode: UploadMode): void {
    this.uploadMode.set(mode);
    this.errorBanner.set(null);
  }

  onDragOver(event: DragEvent): void {
    event.preventDefault();
    this.isDragging.set(true);
  }

  onDragLeave(): void {
    this.isDragging.set(false);
  }

  onDrop(event: DragEvent): void {
    event.preventDefault();
    this.isDragging.set(false);
    const file = event.dataTransfer?.files?.[0];
    if (file) {
      this.startUpload(file);
    }
  }

  onFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    if (file) {
      this.startUpload(file);
      input.value = '';
    }
  }

  startUpload(file: File): void {
    this.errorBanner.set(null);
    this.uploadingFileName.set(file.name);

    const upload$ =
      this.uploadMode() === 'presigned'
        ? this.storageService.uploadViaPresignedUrl(file)
        : this.storageService.uploadViaServerStream(file);

    upload$.subscribe({
      next: (progress) => {
        this.activeUpload.set(progress);
        if (progress.phase === 'completed') {
          this.refreshFiles();
          setTimeout(() => {
            this.activeUpload.set(null);
            this.uploadingFileName.set(null);
          }, 1200);
        }
      },
      error: (err) => {
        this.activeUpload.set(null);
        this.uploadingFileName.set(null);
        this.handleError(err);
      },
    });
  }

  downloadViaPresignedUrl(file: StoredFileDto): void {
    this.errorBanner.set(null);
    this.storageService.getPresignedDownloadUrl(file.id).subscribe({
      next: (res) => {
        window.open(res.downloadUrl, '_blank', 'noopener');
      },
      error: (err) => this.handleError(err),
    });
  }

  downloadViaApiStream(file: StoredFileDto): void {
    const url = this.storageService.getStreamDownloadUrl(file.id);
    window.open(url, '_blank', 'noopener');
  }

  deleteFile(file: StoredFileDto): void {
    this.errorBanner.set(null);
    this.storageService.deleteFile(file.id).subscribe({
      next: () => {
        this.files.update((current) => current.filter((f) => f.id !== file.id));
      },
      error: (err) => this.handleError(err),
    });
  }

  dismissError(): void {
    this.errorBanner.set(null);
  }

  private handleError(err: unknown): void {
    if (err instanceof HttpErrorResponse) {
      if (err.status === 0) {
        this.errorBanner.set({
          code: 'Network / CORS Unreachable',
          message:
            'Could not reach C# API (:5000) or MinIO S3 (:9000). Ensure both the API and `docker compose up -d` are running.',
        });
        return;
      }

      const problem = err.error;
      if (problem && (problem.detail || problem.title)) {
        this.errorBanner.set({
          code: problem.code ?? problem.title ?? `HTTP ${err.status}`,
          message: problem.detail ?? problem.title,
        });
        return;
      }

      this.errorBanner.set({
        code: `HTTP ${err.status}`,
        message: err.message,
      });
      return;
    }

    this.errorBanner.set({
      code: 'Workshop Todo / Error',
      message: err instanceof Error ? err.message : 'An unexpected error occurred.',
    });
  }
}
