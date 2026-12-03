using FileStorage.Domain.Files;
using FileStorage.Domain.Files.Events;
using FileStorage.Domain.Files.ValueObjects;
using FileStorage.Domain.Primitives;

namespace FileStorage.Tests;

public sealed class StoredFileDomainTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("../secrets.txt")]
    [InlineData("folder/invoice.pdf")]
    [InlineData("folder\\invoice.pdf")]
    [InlineData("   ")]
    public void FileName_Rejects_PathTraversal_Or_EmptyNames(string invalidName)
    {
        Assert.Throws<DomainException>(() => FileName.Create(invalidName));
    }

    [Fact]
    public void ContentType_Normalizes_AllowedMimeType_And_Rejects_Executables()
    {
        var pdf = ContentType.Create("APPLICATION/PDF; charset=binary");
        Assert.Equal("application/pdf", pdf.Value);

        Assert.Throws<DomainException>(() => ContentType.Create("application/x-msdownload"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-50)]
    [InlineData(FileSize.MaxBytes + 1)]
    public void FileSize_Enforces_Bounds(long invalidBytes)
    {
        Assert.Throws<DomainException>(() => FileSize.Create(invalidBytes));
    }

    [Fact]
    public void StorageKey_Isolates_BucketKey_From_UserSuppliedFileName()
    {
        var id = FileId.From(Guid.Parse("11111111-2222-3333-4444-555555555555"));
        var name = FileName.Create("Quarterly Report (Final).PDF");

        var key = StorageKey.Generate(id, name, FixedNow);

        Assert.Equal("uploads/2026/12/11111111222233334444555555555555.pdf", key.Value);
    }

    [Fact]
    public void PresignedUpload_Lifecycle_Transitions_Pending_To_Available_And_RaisesEvent()
    {
        var file = StoredFile.InitiatePresignedUpload(
            FileName.Create("architecture.png"),
            ContentType.Create("image/png"),
            FileSize.Create(2048),
            FixedNow);

        Assert.Equal(FileStatus.PendingUpload, file.Status);
        Assert.Throws<DomainException>(() => file.EnsureDownloadable());

        var confirmedAt = FixedNow.AddMinutes(1);
        file.ConfirmUpload(FileSize.Create(2048), "etag-abc", confirmedAt);

        Assert.Equal(FileStatus.Available, file.Status);
        Assert.Equal("etag-abc", file.ETag);
        Assert.Equal(confirmedAt, file.UploadedAtUtc);
        Assert.Single(file.DomainEvents.OfType<FileUploadedDomainEvent>());
    }

    [Fact]
    public void ConfirmUpload_Rejects_TamperedByteSize()
    {
        var file = StoredFile.InitiatePresignedUpload(
            FileName.Create("notes.txt"),
            ContentType.Create("text/plain"),
            FileSize.Create(100),
            FixedNow);

        var ex = Assert.Throws<DomainException>(() =>
            file.ConfirmUpload(FileSize.Create(999), "etag-tampered", FixedNow));

        Assert.Equal("File.SizeMismatch", ex.Code);
        Assert.Equal(FileStatus.PendingUpload, file.Status);
    }

    [Fact]
    public void MarkAsDeleted_TransitionsStatus_And_Raises_FileDeletedDomainEvent()
    {
        var id = FileId.New();
        var name = FileName.Create("archive.zip");
        var key = StorageKey.Generate(id, name, FixedNow);

        var file = StoredFile.CreateFromStream(
            id,
            name,
            ContentType.Create("application/zip"),
            FileSize.Create(4096),
            key,
            "etag-1",
            FixedNow);

        file.ClearDomainEvents();
        file.MarkAsDeleted(FixedNow.AddHours(1));

        Assert.Equal(FileStatus.Deleted, file.Status);
        var deletedEvt = Assert.Single(file.DomainEvents.OfType<FileDeletedDomainEvent>());
        Assert.Equal(key, deletedEvt.StorageKey);
        Assert.Throws<DomainException>(() => file.EnsureDownloadable());
    }
}
