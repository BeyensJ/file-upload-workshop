using FastEndpoints;
using FileStorage.Application.Files;
using FileStorage.Application.Storage;
using FileStorage.Domain.Files.ValueObjects;
using FileStorage.Domain.Primitives;

namespace FileStorage.Api.Features.Files.GetDownloadUrl;

public sealed record GetDownloadUrlRequest
{
    public Guid Id { get; init; }
}

public sealed record GetDownloadUrlResponse(
    string DownloadUrl,
    string FileName,
    DateTimeOffset ExpiresAtUtc);

public sealed class GetDownloadUrlEndpoint(
    IStoredFileRepository repository,
    IBlobStorage blobStorage,
    TimeProvider timeProvider) : Endpoint<GetDownloadUrlRequest, GetDownloadUrlResponse>
{
    private static readonly TimeSpan DownloadUrlTtl = TimeSpan.FromMinutes(5);

    public override void Configure()
    {
        Get("/files/{id:guid}/download-url");
        AllowAnonymous();
        Summary(s =>
        {
            s.Summary = "Slice 3: Generates a short-lived Presigned S3 GET URL with Content-Disposition filename.";
        });
    }

    public override async Task HandleAsync(GetDownloadUrlRequest req, CancellationToken ct)
    {
        var fileId = FileId.From(req.Id);
        var storedFile = await repository.GetByIdAsync(fileId, ct)
            ?? throw new DomainException("File.NotFound", $"File '{req.Id}' was not found.", DomainErrorType.NotFound);

        storedFile.EnsureDownloadable();

        var now = timeProvider.GetUtcNow();
        var downloadUrl = await blobStorage.GetPresignedDownloadUrlAsync(
            storedFile.StorageKey,
            storedFile.OriginalName,
            DownloadUrlTtl,
            ct);

        await Send.OkAsync(
            new GetDownloadUrlResponse(downloadUrl, storedFile.OriginalName.Value, now.Add(DownloadUrlTtl)),
            ct);
    }
}
