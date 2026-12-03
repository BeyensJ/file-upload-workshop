using FastEndpoints;
using FileStorage.Application.Files;
using FileStorage.Application.Storage;
using FileStorage.Domain.Files;
using FileStorage.Domain.Files.ValueObjects;
using FluentValidation;

namespace FileStorage.Api.Features.Files.InitiateUpload;

public sealed record InitiateUploadRequest(
    string FileName,
    string ContentType,
    long SizeBytes);

public sealed record InitiateUploadResponse(
    Guid FileId,
    string UploadUrl,
    string StorageKey,
    DateTimeOffset ExpiresAtUtc);

public sealed class InitiateUploadValidator : Validator<InitiateUploadRequest>
{
    public InitiateUploadValidator()
    {
        RuleFor(x => x.FileName).NotEmpty().MaximumLength(FileName.MaxLength);
        RuleFor(x => x.ContentType).NotEmpty();
        RuleFor(x => x.SizeBytes).GreaterThan(0).LessThanOrEqualTo(FileSize.MaxBytes);
    }
}

public sealed class InitiateUploadEndpoint(
    IStoredFileRepository repository,
    IUnitOfWork unitOfWork,
    IBlobStorage blobStorage,
    TimeProvider timeProvider) : Endpoint<InitiateUploadRequest, InitiateUploadResponse>
{
    private static readonly TimeSpan UploadUrlTtl = TimeSpan.FromMinutes(10);

    public override void Configure()
    {
        Post("/files/presigned/initiate");
        AllowAnonymous();
        Summary(s =>
        {
            s.Summary = "Slice 2 (Step 1 - Claim-Check): Creates a PendingUpload aggregate and returns a Presigned S3 PUT URL.";
        });
    }

    public override async Task HandleAsync(InitiateUploadRequest req, CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow();
        var fileName = FileName.Create(req.FileName);
        var contentType = ContentType.Create(req.ContentType);
        var declaredSize = FileSize.Create(req.SizeBytes);

        var storedFile = StoredFile.InitiatePresignedUpload(
            fileName,
            contentType,
            declaredSize,
            now);

        await repository.AddAsync(storedFile, ct);
        await unitOfWork.SaveChangesAsync(ct);

        var uploadUrl = await blobStorage.GetPresignedUploadUrlAsync(
            storedFile.StorageKey,
            storedFile.ContentType,
            UploadUrlTtl,
            ct);

        await Send.OkAsync(
            new InitiateUploadResponse(
                storedFile.Id.Value,
                uploadUrl,
                storedFile.StorageKey.Value,
                now.Add(UploadUrlTtl)),
            ct);
    }
}
