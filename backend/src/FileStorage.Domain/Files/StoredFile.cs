using FileStorage.Domain.Files.Events;
using FileStorage.Domain.Files.ValueObjects;
using FileStorage.Domain.Primitives;

namespace FileStorage.Domain.Files;

/// <summary>
/// DDD Aggregate Root representing the metadata and lifecycle state of a stored file.
/// Binary bytes NEVER enter the Domain layer — they live in S3 object storage referenced by <see cref="StorageKey"/>.
/// </summary>
public sealed class StoredFile : AggregateRoot<FileId>
{
    public FileName OriginalName { get; private set; } = default!;
    public ContentType ContentType { get; private set; } = default!;
    public FileSize Size { get; private set; }
    public StorageKey StorageKey { get; private set; } = default!;
    public FileStatus Status { get; private set; }
    public UploadMethod UploadMethod { get; private set; }
    public string? ETag { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset? UploadedAtUtc { get; private set; }
    public DateTimeOffset? DeletedAtUtc { get; private set; }

    // Required by EF Core
    private StoredFile()
    {
    }

    private StoredFile(
        FileId id,
        FileName originalName,
        ContentType contentType,
        FileSize size,
        StorageKey storageKey,
        FileStatus status,
        UploadMethod uploadMethod,
        string? etag,
        DateTimeOffset createdAtUtc,
        DateTimeOffset? uploadedAtUtc)
    {
        Id = id;
        OriginalName = originalName;
        ContentType = contentType;
        Size = size;
        StorageKey = storageKey;
        Status = status;
        UploadMethod = uploadMethod;
        ETag = etag;
        CreatedAtUtc = createdAtUtc;
        UploadedAtUtc = uploadedAtUtc;
    }

    /// <summary>
    /// Slice 1 (Server-Proxied Stream): Creates an immediately Available file record once bytes are streamed to S3.
    /// </summary>
    public static StoredFile CreateFromStream(
        FileId id,
        FileName originalName,
        ContentType contentType,
        FileSize size,
        StorageKey storageKey,
        string? etag,
        DateTimeOffset nowUtc)
    {
        var file = new StoredFile(
            id,
            originalName,
            contentType,
            size,
            storageKey,
            FileStatus.Available,
            UploadMethod.ServerStream,
            etag,
            createdAtUtc: nowUtc,
            uploadedAtUtc: nowUtc);

        file.RaiseDomainEvent(new FileUploadedDomainEvent(
            file.Id,
            file.StorageKey,
            file.ContentType,
            file.Size,
            file.UploadMethod,
            nowUtc));

        return file;
    }

    /// <summary>
    /// Slice 2 Step 1 (Claim-Check Pattern): Creates a PendingUpload ticket before generating a presigned S3 PUT URL.
    /// </summary>
    public static StoredFile InitiatePresignedUpload(
        FileName originalName,
        ContentType contentType,
        FileSize declaredSize,
        DateTimeOffset nowUtc)
    {
        var id = FileId.New();
        var key = StorageKey.Generate(id, originalName, nowUtc);

        return new StoredFile(
            id,
            originalName,
            contentType,
            declaredSize,
            key,
            FileStatus.PendingUpload,
            UploadMethod.PresignedUrl,
            etag: null,
            createdAtUtc: nowUtc,
            uploadedAtUtc: null);
    }

    /// <summary>
    /// Slice 2 Step 2 (Claim-Check Pattern): Confirms upload after verifying S3 HeadObject metadata.
    /// </summary>
    public void ConfirmUpload(FileSize actualSizeFromS3, string? etag, DateTimeOffset nowUtc)
    {
        if (Status == FileStatus.Available)
        {
            // Idempotent confirmation if client retries network request
            return;
        }

        if (Status == FileStatus.Deleted)
        {
            throw new DomainException(
                "File.AlreadyDeleted",
                "Cannot confirm upload of a deleted file.",
                DomainErrorType.Conflict);
        }

        if (actualSizeFromS3.Bytes != Size.Bytes)
        {
            throw new DomainException(
                "File.SizeMismatch",
                $"Uploaded object size ({actualSizeFromS3.Bytes:N0} bytes) does not match declared size ({Size.Bytes:N0} bytes).",
                DomainErrorType.Validation);
        }

        Size = actualSizeFromS3;
        ETag = etag;
        Status = FileStatus.Available;
        UploadedAtUtc = nowUtc;

        RaiseDomainEvent(new FileUploadedDomainEvent(
            Id,
            StorageKey,
            ContentType,
            Size,
            UploadMethod,
            nowUtc));
    }

    public void EnsureDownloadable()
    {
        if (Status == FileStatus.PendingUpload)
        {
            throw new DomainException(
                "File.UploadNotConfirmed",
                "File upload has not been confirmed yet.",
                DomainErrorType.Conflict);
        }

        if (Status == FileStatus.Deleted)
        {
            throw new DomainException(
                "File.Deleted",
                "File has been deleted and is no longer available.",
                DomainErrorType.NotFound);
        }
    }

    public void MarkAsDeleted(DateTimeOffset nowUtc)
    {
        if (Status == FileStatus.Deleted)
        {
            return;
        }

        Status = FileStatus.Deleted;
        DeletedAtUtc = nowUtc;

        RaiseDomainEvent(new FileDeletedDomainEvent(Id, StorageKey, nowUtc));
    }
}
