using FileStorage.Domain.Primitives;

namespace FileStorage.Domain.Files.ValueObjects;

public readonly record struct FileSize
{
    public const long MaxBytes = 100L * 1024 * 1024; // 100 MB workshop limit

    public long Bytes { get; }

    private FileSize(long bytes) => Bytes = bytes;

    public static FileSize Create(long bytes)
    {
        if (bytes <= 0)
        {
            throw new DomainException("File.EmptyPayload", "File size must be greater than zero bytes.");
        }

        if (bytes > MaxBytes)
        {
            throw new DomainException(
                "File.TooLarge",
                $"File size ({bytes:N0} bytes) exceeds the maximum allowed limit of {MaxBytes / (1024 * 1024)} MB.");
        }

        return new FileSize(bytes);
    }

    public string ToHumanReadable() => Bytes switch
    {
        < 1024 => $"{Bytes} B",
        < 1024 * 1024 => $"{Bytes / 1024.0:F1} KB",
        _ => $"{Bytes / (1024.0 * 1024.0):F2} MB"
    };

    public override string ToString() => ToHumanReadable();
}
