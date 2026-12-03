using FileStorage.Domain.Primitives;

namespace FileStorage.Domain.Files.ValueObjects;

public sealed record FileName
{
    public const int MaxLength = 255;

    public string Value { get; }
    public string Extension { get; }

    private FileName(string value, string extension)
    {
        Value = value;
        Extension = extension;
    }

    public static FileName Create(string? rawName)
    {
        if (string.IsNullOrWhiteSpace(rawName))
        {
            throw new DomainException("File.EmptyName", "File name is required.");
        }

        var trimmed = rawName.Trim();

        // Reject path traversal or directory separators instead of silently trusting client input
        if (trimmed.Contains('/') || trimmed.Contains('\\') || trimmed.Contains("..", StringComparison.Ordinal))
        {
            throw new DomainException("File.InvalidName", "File name must not contain path separators or '..' segments.");
        }

        if (trimmed.Any(char.IsControl))
        {
            throw new DomainException("File.InvalidName", "File name contains invalid control characters.");
        }

        if (trimmed.Length > MaxLength)
        {
            throw new DomainException("File.NameTooLong", $"File name cannot exceed {MaxLength} characters.");
        }

        var ext = Path.GetExtension(trimmed).ToLowerInvariant();
        return new FileName(trimmed, ext);
    }

    public override string ToString() => Value;
}
