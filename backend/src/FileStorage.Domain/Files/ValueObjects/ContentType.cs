using FileStorage.Domain.Primitives;

namespace FileStorage.Domain.Files.ValueObjects;

public sealed record ContentType
{
    private static readonly HashSet<string> AllowedMimeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/png",
        "image/jpeg",
        "image/webp",
        "image/gif",
        "image/svg+xml",
        "application/pdf",
        "text/plain",
        "text/csv",
        "text/markdown",
        "application/json",
        "application/zip"
    };

    public static IReadOnlyCollection<string> SupportedTypes => AllowedMimeTypes;

    public string Value { get; }

    private ContentType(string value) => Value = value;

    public static ContentType Create(string? rawMimeType)
    {
        if (string.IsNullOrWhiteSpace(rawMimeType))
        {
            throw new DomainException("File.EmptyContentType", "Content-Type is required.");
        }

        // Strip optional parameters like "; charset=utf-8"
        var normalized = rawMimeType.Split(';', 2)[0].Trim().ToLowerInvariant();

        if (!AllowedMimeTypes.Contains(normalized))
        {
            throw new DomainException(
                "File.UnsupportedContentType",
                $"Content-Type '{normalized}' is not permitted. Allowed types: {string.Join(", ", AllowedMimeTypes)}.");
        }

        return new ContentType(normalized);
    }

    public override string ToString() => Value;
}
