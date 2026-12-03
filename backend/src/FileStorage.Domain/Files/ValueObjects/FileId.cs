using FileStorage.Domain.Primitives;

namespace FileStorage.Domain.Files.ValueObjects;

public readonly record struct FileId(Guid Value)
{
    public static FileId New() => new(Guid.NewGuid());

    public static FileId From(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new DomainException("File.EmptyId", "File identifier cannot be empty.");
        }

        return new FileId(value);
    }

    public override string ToString() => Value.ToString();
}
