export type UploadMode = 'presigned' | 'stream';

export interface StoredFileDto {
  id: string;
  originalName: string;
  contentType: string;
  sizeBytes: number;
  formattedSize: string;
  storageKey: string;
  status: 'PendingUpload' | 'Available' | 'Deleted';
  uploadMethod: 'ServerStream' | 'PresignedUrl';
  createdAtUtc: string;
  uploadedAtUtc: string | null;
}

export interface ListFilesResponse {
  files: StoredFileDto[];
  maxFileSizeBytes: number;
  allowedContentTypes: string[];
}

export interface InitiateUploadResponse {
  fileId: string;
  uploadUrl: string;
  storageKey: string;
  expiresAtUtc: string;
}

export interface GetDownloadUrlResponse {
  downloadUrl: string;
  fileName: string;
  expiresAtUtc: string;
}

export interface UploadProgressEvent {
  phase: 'initiating' | 'uploading' | 'confirming' | 'completed';
  percent: number;
  file?: StoredFileDto;
}
