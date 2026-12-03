using FileStorage.Domain.Files;
using FileStorage.Domain.Files.ValueObjects;

namespace FileStorage.Application.Files;

public interface IStoredFileRepository
{
    Task<StoredFile?> GetByIdAsync(FileId id, CancellationToken ct = default);
    Task<IReadOnlyList<StoredFile>> ListActiveAsync(CancellationToken ct = default);
    Task<IReadOnlyList<StoredFile>> ListAbandonedUploadsAsync(DateTimeOffset olderThanUtc, CancellationToken ct = default);
    Task AddAsync(StoredFile file, CancellationToken ct = default);
}

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
