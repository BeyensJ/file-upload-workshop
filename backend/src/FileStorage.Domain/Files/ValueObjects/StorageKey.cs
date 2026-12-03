using FileStorage.Domain.Primitives;

namespace FileStorage.Domain.Files.ValueObjects;

/// <summary>
/// S3 Object Key decoupled from the user-supplied filename to prevent collisions and path injection.
/// Format: uploads/{yyyy}/{MM}/{fileId}{extension}
/// </summary>
public sealed record StorageKey
{
    public string Value { get; }

    private StorageKey(string value) => Value = value;

    public static StorageKey Generate(FileId fileId, FileName originalFileName, DateTimeOffset createdAtUtc)
    {
        var safeExtension = originalFileName.Extension;
        var key = $"uploads/{createdAtUtc:yyyy}/{createdAtUtc:MM}/{fileId.Value:N}{safeExtension}";
        return new StorageKey(key);
    }

    public static StorageKey FromExisting(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DomainException("File.EmptyStorageKey", "Storage key cannot be empty.");
        }

        return new StorageKey(value);
    }

    public override string ToString() => Value;
}
