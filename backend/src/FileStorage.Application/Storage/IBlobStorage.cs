using FileStorage.Domain.Files.ValueObjects;

namespace FileStorage.Application.Storage;

public sealed record BlobMetadata(long SizeBytes, string ContentType, string? ETag);

public sealed record BlobDownloadStream(Stream Stream, string ContentType, long ContentLength) : IAsyncDisposable
{
    public ValueTask DisposeAsync() => Stream.DisposeAsync();
}

/// <summary>
/// Clean Architecture Port for S3-compatible object storage.
/// Notice zero AWS / MinIO SDK types leak into Application or Domain!
/// </summary>
public interface IBlobStorage
{
    Task<string?> UploadStreamAsync(
        StorageKey key,
        Stream content,
        ContentType contentType,
        CancellationToken ct = default);

    Task<BlobDownloadStream> OpenReadStreamAsync(
        StorageKey key,
        CancellationToken ct = default);

    Task<string> GetPresignedUploadUrlAsync(
        StorageKey key,
        ContentType contentType,
        TimeSpan expiresIn,
        CancellationToken ct = default);

    Task<string> GetPresignedDownloadUrlAsync(
        StorageKey key,
        FileName downloadFileName,
        TimeSpan expiresIn,
        CancellationToken ct = default);

    Task<BlobMetadata?> GetObjectMetadataAsync(
        StorageKey key,
        CancellationToken ct = default);

    Task DeleteObjectAsync(
        StorageKey key,
        CancellationToken ct = default);
}
