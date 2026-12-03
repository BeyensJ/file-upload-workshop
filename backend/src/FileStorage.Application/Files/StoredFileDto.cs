using FileStorage.Domain.Files;

namespace FileStorage.Application.Files;

public sealed record StoredFileDto(
    Guid Id,
    string OriginalName,
    string ContentType,
    long SizeBytes,
    string FormattedSize,
    string StorageKey,
    string Status,
    string UploadMethod,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? UploadedAtUtc)
{
    public static StoredFileDto FromDomain(StoredFile file) => new(
        file.Id.Value,
        file.OriginalName.Value,
        file.ContentType.Value,
        file.Size.Bytes,
        file.Size.ToHumanReadable(),
        file.StorageKey.Value,
        file.Status.ToString(),
        file.UploadMethod.ToString(),
        file.CreatedAtUtc,
        file.UploadedAtUtc);
}
