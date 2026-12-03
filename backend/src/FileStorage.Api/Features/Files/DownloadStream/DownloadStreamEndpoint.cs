using FastEndpoints;
using FileStorage.Application.Files;
using FileStorage.Application.Storage;
using FileStorage.Domain.Files.ValueObjects;
using FileStorage.Domain.Primitives;

namespace FileStorage.Api.Features.Files.DownloadStream;

public sealed record DownloadStreamRequest
{
    public Guid Id { get; init; }
}

public sealed class DownloadStreamEndpoint(
    IStoredFileRepository repository,
    IBlobStorage blobStorage) : Endpoint<DownloadStreamRequest>
{
    public override void Configure()
    {
        Get("/files/{id:guid}/stream");
        AllowAnonymous();
        Summary(s => s.Summary = "Slice 1: Streams file bytes from S3 through the C# API.");
    }

    public override async Task HandleAsync(DownloadStreamRequest req, CancellationToken ct)
    {
        var fileId = FileId.From(req.Id);
        var storedFile = await repository.GetByIdAsync(fileId, ct)
            ?? throw new DomainException("File.NotFound", $"File '{req.Id}' was not found.", DomainErrorType.NotFound);

        storedFile.EnsureDownloadable();

        await using var blob = await blobStorage.OpenReadStreamAsync(storedFile.StorageKey, ct);

        await Send.StreamAsync(
            stream: blob.Stream,
            fileName: storedFile.OriginalName.Value,
            fileLengthBytes: blob.ContentLength,
            contentType: storedFile.ContentType.Value,
            cancellation: ct);
    }
}
