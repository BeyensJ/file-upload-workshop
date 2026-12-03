namespace FileStorage.Domain.Files;

public enum FileStatus
{
    PendingUpload = 0,
    Available = 1,
    Deleted = 2
}

public enum UploadMethod
{
    ServerStream = 0,
    PresignedUrl = 1
}
