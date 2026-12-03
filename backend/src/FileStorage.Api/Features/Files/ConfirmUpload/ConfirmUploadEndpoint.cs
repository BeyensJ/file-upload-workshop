using FastEndpoints;
using FileStorage.Application.Files;
using FileStorage.Application.Storage;
using FileStorage.Domain.Files.ValueObjects;
using FileStorage.Domain.Primitives;

namespace FileStorage.Api.Features.Files.ConfirmUpload;

public sealed record ConfirmUploadRequest
{
    public Guid Id { get; init; }
}

public sealed class ConfirmUploadEndpoint(
    IStoredFileRepository repository,
    IUnitOfWork unitOfWork,
    IBlobStorage blobStorage,
    TimeProvider timeProvider) : Endpoint<ConfirmUploadRequest, StoredFileDto>
{
    public override void Configure()
    {
        Post("/files/{id:guid}/confirm");
        AllowAnonymous();
        Summary(s =>
        {
            s.Summary = "Slice 2 (Step 2 - Claim-Check): Verifies object metadata in S3 via HeadObject and marks aggregate Available.";
        });
    }

    public override async Task HandleAsync(ConfirmUploadRequest req, CancellationToken ct)
    {
        var fileId = FileId.From(req.Id);
        var storedFile = await repository.GetByIdAsync(fileId, ct)
            ?? throw new DomainException("File.NotFound", $"File '{req.Id}' was not found.", DomainErrorType.NotFound);

        var metadata = await blobStorage.GetObjectMetadataAsync(storedFile.StorageKey, ct)
            ?? throw new DomainException(
                "File.BlobNotUploaded",
                "Object has not been uploaded to S3 yet. Complete the PUT to the presigned URL before confirming.",
                DomainErrorType.Conflict);

        var actualSize = FileSize.Create(metadata.SizeBytes);
        storedFile.ConfirmUpload(actualSize, metadata.ETag, timeProvider.GetUtcNow());

        await unitOfWork.SaveChangesAsync(ct);

        await Send.OkAsync(StoredFileDto.FromDomain(storedFile), ct);
    }
}
