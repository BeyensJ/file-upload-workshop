using FileStorage.Application.Files;
using FileStorage.Domain.Files;
using FileStorage.Domain.Files.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace FileStorage.Infrastructure.Persistence;

internal sealed class StoredFileRepository(AppDbContext dbContext) : IStoredFileRepository
{
    public async Task<StoredFile?> GetByIdAsync(FileId id, CancellationToken ct = default) =>
        await dbContext.StoredFiles.FirstOrDefaultAsync(f => f.Id == id, ct);

    public async Task<IReadOnlyList<StoredFile>> ListActiveAsync(CancellationToken ct = default)
    {
        // SQLite evaluates DateTimeOffset ordering reliably in-memory or as ISO strings; ordering on client after filtering active rows is rock-solid
        var files = await dbContext.StoredFiles
            .AsNoTracking()
            .Where(f => f.Status != FileStatus.Deleted)
            .ToListAsync(ct);

        return files
            .OrderByDescending(f => f.CreatedAtUtc)
            .ToList();
    }

    public async Task<IReadOnlyList<StoredFile>> ListAbandonedUploadsAsync(
        DateTimeOffset olderThanUtc,
        CancellationToken ct = default)
    {
        var pending = await dbContext.StoredFiles
            .Where(f => f.Status == FileStatus.PendingUpload)
            .ToListAsync(ct);

        return pending
            .Where(f => f.CreatedAtUtc < olderThanUtc)
            .ToList();
    }

    public async Task AddAsync(StoredFile file, CancellationToken ct = default) =>
        await dbContext.StoredFiles.AddAsync(file, ct);
}
