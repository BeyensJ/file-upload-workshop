using FileStorage.Domain.Files.ValueObjects;
using FileStorage.Domain.Primitives;

namespace FileStorage.Domain.Files.Events;

public sealed record FileUploadedDomainEvent(
    FileId FileId,
    StorageKey StorageKey,
    ContentType ContentType,
    FileSize Size,
    UploadMethod UploadMethod,
    DateTimeOffset OccurredOnUtc) : IDomainEvent;

public sealed record FileDeletedDomainEvent(
    FileId FileId,
    StorageKey StorageKey,
    DateTimeOffset OccurredOnUtc) : IDomainEvent;
