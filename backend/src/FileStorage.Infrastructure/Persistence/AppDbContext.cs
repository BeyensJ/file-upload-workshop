using FileStorage.Application.Files;
using FileStorage.Application.Storage;
using FileStorage.Domain.Files;
using FileStorage.Domain.Files.Events;
using FileStorage.Domain.Files.ValueObjects;
using FileStorage.Domain.Primitives;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FileStorage.Infrastructure.Persistence;

internal sealed class AppDbContext(
    DbContextOptions<AppDbContext> options,
    IBlobStorage blobStorage,
    ILogger<AppDbContext> logger) : DbContext(options), IUnitOfWork
{
    public DbSet<StoredFile> StoredFiles => Set<StoredFile>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<StoredFile>(builder =>
        {
            builder.ToTable("StoredFiles");
            builder.HasKey(f => f.Id);

            builder.Property(f => f.Id)
                .HasConversion(id => id.Value, guid => FileId.From(guid));

            builder.Property(f => f.OriginalName)
                .HasMaxLength(FileName.MaxLength)
                .HasConversion(name => name.Value, raw => FileName.Create(raw))
                .IsRequired();

            builder.Property(f => f.ContentType)
                .HasMaxLength(128)
                .HasConversion(ct => ct.Value, raw => ContentType.Create(raw))
                .IsRequired();

            builder.Property(f => f.Size)
                .HasConversion(size => size.Bytes, bytes => FileSize.Create(bytes))
                .IsRequired();

            builder.Property(f => f.StorageKey)
                .HasMaxLength(512)
                .HasConversion(key => key.Value, raw => StorageKey.FromExisting(raw))
                .IsRequired();

            builder.Property(f => f.Status)
                .HasConversion<string>()
                .HasMaxLength(32)
                .IsRequired();

            builder.Property(f => f.UploadMethod)
                .HasConversion<string>()
                .HasMaxLength(32)
                .IsRequired();

            builder.Property(f => f.ETag)
                .HasMaxLength(128);

            builder.HasIndex(f => f.StorageKey).IsUnique();
            builder.HasIndex(f => f.Status);

            builder.Ignore(f => f.DomainEvents);
        });
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var domainEvents = ChangeTracker
            .Entries<IHasDomainEvents>()
            .SelectMany(e => e.Entity.DomainEvents)
            .ToList();

        foreach (var entry in ChangeTracker.Entries<IHasDomainEvents>())
        {
            entry.Entity.ClearDomainEvents();
        }

        var result = await base.SaveChangesAsync(cancellationToken);

        foreach (var domainEvent in domainEvents)
        {
            await DispatchDomainEventAsync(domainEvent, cancellationToken);
        }

        return result;
    }

    private async Task DispatchDomainEventAsync(IDomainEvent domainEvent, CancellationToken ct)
    {
        switch (domainEvent)
        {
            case FileUploadedDomainEvent uploaded:
                logger.LogInformation(
                    "Domain Event: File {FileId} uploaded via {UploadMethod} to S3 key {StorageKey} ({Size})",
                    uploaded.FileId,
                    uploaded.UploadMethod,
                    uploaded.StorageKey,
                    uploaded.Size);
                break;

            case FileDeletedDomainEvent deleted:
                logger.LogInformation(
                    "Domain Event: File {FileId} marked deleted — removing S3 object {StorageKey}",
                    deleted.FileId,
                    deleted.StorageKey);
                try
                {
                    await blobStorage.DeleteObjectAsync(deleted.StorageKey, ct);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Failed to delete S3 object {StorageKey}; sweep worker can retry.", deleted.StorageKey);
                }
                break;
        }
    }
}
