using FastEndpoints;
using FileStorage.Application.Files;
using FileStorage.Application.Storage;
using FileStorage.Domain.Files;
using FileStorage.Domain.Files.ValueObjects;
using FluentValidation;

namespace FileStorage.Api.Features.Files.UploadStream;

public sealed class UploadStreamRequest
{
    public IFormFile File { get; set; } = default!;
}

public sealed class UploadStreamValidator : Validator<UploadStreamRequest>
{
    public UploadStreamValidator()
    {
        RuleFor(x => x.File)
            .NotNull()
            .WithMessage("A multipart file must be provided in the 'file' form field.");
    }
}

public sealed class UploadStreamEndpoint(
    IBlobStorage blobStorage,
    IStoredFileRepository repository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ILogger<UploadStreamEndpoint> logger) : Endpoint<UploadStreamRequest, StoredFileDto>
{
    public override void Configure()
    {
        Post("/files/stream");
        AllowAnonymous();
        AllowFileUploads();
        Summary(s =>
        {
            s.Summary = "Slice 1: Streams a multipart file upload through the C# API into S3.";
            s.Description = "Best for small files where server-side stream inspection is desired.";
        });
    }

    public override async Task HandleAsync(UploadStreamRequest req, CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow();
        var fileId = FileId.New();
        var fileName = FileName.Create(req.File.FileName);
        var contentType = ContentType.Create(req.File.ContentType);
        var fileSize = FileSize.Create(req.File.Length);
        var storageKey = StorageKey.Generate(fileId, fileName, now);

        // Stream directly from HTTP request body to MinIO without buffering byte[] in RAM!
        await using var stream = req.File.OpenReadStream();
        var etag = await blobStorage.UploadStreamAsync(storageKey, stream, contentType, ct);

        try
        {
            var storedFile = StoredFile.CreateFromStream(
                fileId,
                fileName,
                contentType,
                fileSize,
                storageKey,
                etag,
                now);

            await repository.AddAsync(storedFile, ct);
            await unitOfWork.SaveChangesAsync(ct);

            await Send.OkAsync(StoredFileDto.FromDomain(storedFile), ct);
        }
        catch (Exception ex)
        {
            // Compensating action: prevent orphaned S3 objects if SQLite commit fails!
            logger.LogWarning(ex, "Database save failed after S3 upload; deleting orphaned S3 key {StorageKey}", storageKey);
            await blobStorage.DeleteObjectAsync(storageKey, CancellationToken.None);
            throw;
        }
    }
}
