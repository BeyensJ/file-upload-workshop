using FastEndpoints;
using FileStorage.Application.Files;
using FileStorage.Domain.Files.ValueObjects;

namespace FileStorage.Api.Features.Files.ListFiles;

public sealed record ListFilesResponse(
    IReadOnlyList<StoredFileDto> Files,
    long MaxFileSizeBytes,
    IReadOnlyCollection<string> AllowedContentTypes);

public sealed class ListFilesEndpoint(IStoredFileRepository repository)
    : EndpointWithoutRequest<ListFilesResponse>
{
    public override void Configure()
    {
        Get("/files");
        AllowAnonymous();
        Summary(s => s.Summary = "Lists all active files and domain upload constraints.");
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var files = await repository.ListActiveAsync(ct);
        var dtos = files.Select(StoredFileDto.FromDomain).ToList();

        await Send.OkAsync(
            new ListFilesResponse(dtos, FileSize.MaxBytes, ContentType.SupportedTypes),
            ct);
    }
}
