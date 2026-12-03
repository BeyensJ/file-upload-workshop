using FileStorage.Application.Files;
using FileStorage.Application.Storage;
using FileStorage.Domain.Files;
using FileStorage.Domain.Files.ValueObjects;
using FileStorage.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FileStorage.Tests;

public sealed class InfrastructurePersistenceTests : IAsyncLifetime
{
    private readonly string _tempDbPath = Path.Combine(Path.GetTempPath(), $"filestorage-sqlite-{Guid.NewGuid():N}.db");
    private readonly RecordingBlobStorage _blobSpy = new();
    private ServiceProvider _provider = default!;

    public async Task InitializeAsync()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Database"] = $"Data Source={_tempDbPath}",
                ["S3Storage:ServiceUrl"] = "http://localhost:9000",
                ["S3Storage:BucketName"] = "workshop-files"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(config);
        services.RemoveAll<IBlobStorage>();
        services.AddSingleton<IBlobStorage>(_blobSpy);

        _provider = services.BuildServiceProvider();

        // Create SQLite schema via EnsureCreated inside a scope
        await using var scope = _provider.CreateAsyncScope();
        var repo = scope.ServiceProvider.GetRequiredService<IStoredFileRepository>();
        // Trigger DbContext creation
        await _provider.InitializeInfrastructureAsync();
    }

    public async Task DisposeAsync()
    {
        await _provider.DisposeAsync();
        if (File.Exists(_tempDbPath))
        {
            File.Delete(_tempDbPath);
        }
    }

    [Fact]
    public async Task Sqlite_Persists_ValueObjects_And_Dispatches_DeleteDomainEvent_To_BlobStorage()
    {
        var now = new DateTimeOffset(2026, 12, 2, 11, 0, 0, TimeSpan.Zero);
        FileId savedId;
        StorageKey savedKey;

        // 1. Save PendingUpload aggregate to SQLite
        await using (var scope = _provider.CreateAsyncScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<IStoredFileRepository>();
            var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var file = StoredFile.InitiatePresignedUpload(
                FileName.Create("workshop-slides.pdf"),
                ContentType.Create("application/pdf"),
                FileSize.Create(512_000),
                now);

            savedId = file.Id;
            savedKey = file.StorageKey;

            await repo.AddAsync(file);
            await uow.SaveChangesAsync();
        }

        // 2. Reload in fresh DbContext scope, confirm upload, and verify active listing
        await using (var scope = _provider.CreateAsyncScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<IStoredFileRepository>();
            var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var reloaded = await repo.GetByIdAsync(savedId);
            Assert.NotNull(reloaded);
            Assert.Equal("workshop-slides.pdf", reloaded.OriginalName.Value);
            Assert.Equal(FileStatus.PendingUpload, reloaded.Status);

            reloaded.ConfirmUpload(FileSize.Create(512_000), "etag-sqlite", now.AddSeconds(15));
            await uow.SaveChangesAsync();

            var active = await repo.ListActiveAsync();
            Assert.Single(active);

            // 3. Delete file -> AppDbContext dispatches FileDeletedDomainEvent -> calls IBlobStorage.DeleteObjectAsync
            reloaded.MarkAsDeleted(now.AddMinutes(5));
            await uow.SaveChangesAsync();
        }

        Assert.Contains(savedKey.Value, _blobSpy.DeletedKeys);

        await using (var verifyScope = _provider.CreateAsyncScope())
        {
            var repo = verifyScope.ServiceProvider.GetRequiredService<IStoredFileRepository>();
            Assert.Empty(await repo.ListActiveAsync());
        }
    }

    private sealed class RecordingBlobStorage : IBlobStorage
    {
        public List<string> DeletedKeys { get; } = [];

        public Task<string?> UploadStreamAsync(StorageKey key, Stream content, ContentType contentType, CancellationToken ct = default) =>
            Task.FromResult<string?>("etag");

        public Task<BlobDownloadStream> OpenReadStreamAsync(StorageKey key, CancellationToken ct = default) =>
            throw new NotImplementedException();

        public Task<string> GetPresignedUploadUrlAsync(StorageKey key, ContentType contentType, TimeSpan expiresIn, CancellationToken ct = default) =>
            Task.FromResult("http://localhost:9000/put");

        public Task<string> GetPresignedDownloadUrlAsync(StorageKey key, FileName downloadFileName, TimeSpan expiresIn, CancellationToken ct = default) =>
            Task.FromResult("http://localhost:9000/get");

        public Task<BlobMetadata?> GetObjectMetadataAsync(StorageKey key, CancellationToken ct = default) =>
            Task.FromResult<BlobMetadata?>(null);

        public Task DeleteObjectAsync(StorageKey key, CancellationToken ct = default)
        {
            DeletedKeys.Add(key.Value);
            return Task.CompletedTask;
        }
    }
}
