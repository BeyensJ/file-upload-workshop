using System.Net;
using Amazon.S3;
using Amazon.S3.Model;
using FileStorage.Application.Storage;
using FileStorage.Domain.Files.ValueObjects;
using FileStorage.Domain.Primitives;
using Microsoft.Extensions.Options;

namespace FileStorage.Infrastructure.Storage;

internal sealed class S3BlobStorage(
    IAmazonS3 s3Client,
    IOptions<S3StorageOptions> options) : IBlobStorage
{
    private readonly S3StorageOptions _options = options.Value;

    public async Task<string?> UploadStreamAsync(
        StorageKey key,
        Stream content,
        ContentType contentType,
        CancellationToken ct = default)
    {
        var request = new PutObjectRequest
        {
            BucketName = _options.BucketName,
            Key = key.Value,
            InputStream = content,
            ContentType = contentType.Value,
            AutoCloseStream = false
        };

        var response = await s3Client.PutObjectAsync(request, ct);
        return response.ETag?.Trim('"');
    }

    public async Task<BlobDownloadStream> OpenReadStreamAsync(
        StorageKey key,
        CancellationToken ct = default)
    {
        try
        {
            var response = await s3Client.GetObjectAsync(_options.BucketName, key.Value, ct);
            return new BlobDownloadStream(
                response.ResponseStream,
                response.Headers.ContentType ?? "application/octet-stream",
                response.Headers.ContentLength);
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            throw new DomainException(
                "Blob.NotFound",
                $"Object '{key.Value}' was not found in S3 bucket '{_options.BucketName}'.",
                DomainErrorType.NotFound);
        }
    }

    public Task<string> GetPresignedUploadUrlAsync(
        StorageKey key,
        ContentType contentType,
        TimeSpan expiresIn,
        CancellationToken ct = default)
    {
        var request = new GetPreSignedUrlRequest
        {
            BucketName = _options.BucketName,
            Key = key.Value,
            Verb = HttpVerb.PUT,
            ContentType = contentType.Value,
            Expires = DateTime.UtcNow.Add(expiresIn),
            Protocol = ResolveProtocol()
        };

        return s3Client.GetPreSignedURLAsync(request);
    }

    public Task<string> GetPresignedDownloadUrlAsync(
        StorageKey key,
        FileName downloadFileName,
        TimeSpan expiresIn,
        CancellationToken ct = default)
    {
        var request = new GetPreSignedUrlRequest
        {
            BucketName = _options.BucketName,
            Key = key.Value,
            Verb = HttpVerb.GET,
            Expires = DateTime.UtcNow.Add(expiresIn),
            Protocol = ResolveProtocol(),
            ResponseHeaderOverrides = new ResponseHeaderOverrides
            {
                ContentDisposition = $"attachment; filename=\"{downloadFileName.Value}\""
            }
        };

        return s3Client.GetPreSignedURLAsync(request);
    }

    public async Task<BlobMetadata?> GetObjectMetadataAsync(
        StorageKey key,
        CancellationToken ct = default)
    {
        try
        {
            var response = await s3Client.GetObjectMetadataAsync(_options.BucketName, key.Value, ct);
            return new BlobMetadata(
                response.ContentLength,
                response.Headers.ContentType ?? "application/octet-stream",
                response.ETag?.Trim('"'));
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task DeleteObjectAsync(
        StorageKey key,
        CancellationToken ct = default)
    {
        await s3Client.DeleteObjectAsync(_options.BucketName, key.Value, ct);
    }

    /// <summary>
    /// Crucial MinIO / local S3 detail: AWSSDK.S3 defaults Presigned URLs to HTTPS even when ServiceURL is HTTP!
    /// </summary>
    private Protocol ResolveProtocol() =>
        Uri.TryCreate(_options.ServiceUrl, UriKind.Absolute, out var uri) &&
        string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            ? Protocol.HTTP
            : Protocol.HTTPS;
}
