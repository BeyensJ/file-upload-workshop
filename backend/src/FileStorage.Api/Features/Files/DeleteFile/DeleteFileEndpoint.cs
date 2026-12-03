using FastEndpoints;
using FileStorage.Application.Files;
using FileStorage.Domain.Files.ValueObjects;
using FileStorage.Domain.Primitives;

namespace FileStorage.Api.Features.Files.DeleteFile;

public sealed record DeleteFileRequest
{
    public Guid Id { get; init; }
}

public sealed class DeleteFileEndpoint(
    IStoredFileRepository repository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : Endpoint<DeleteFileRequest>
{
    public override void Configure()
    {
        Delete("/files/{id:guid}");
        AllowAnonymous();
        Summary(s =>
        {
            s.Summary = "Slice 3: Soft-deletes the aggregate and dispatches FileDeletedDomainEvent to delete the S3 blob.";
        });
    }

    public override async Task HandleAsync(DeleteFileRequest req, CancellationToken ct)
    {
        var fileId = FileId.From(req.Id);
        var storedFile = await repository.GetByIdAsync(fileId, ct)
            ?? throw new DomainException("File.NotFound", $"File '{req.Id}' was not found.", DomainErrorType.NotFound);

        storedFile.MarkAsDeleted(timeProvider.GetUtcNow());
        await unitOfWork.SaveChangesAsync(ct);

        await Send.NoContentAsync(ct);
    }
}
