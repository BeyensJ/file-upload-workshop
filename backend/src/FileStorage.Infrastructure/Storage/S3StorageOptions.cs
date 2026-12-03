namespace FileStorage.Infrastructure.Storage;

public sealed class S3StorageOptions
{
    public const string SectionName = "S3Storage";

    public string ServiceUrl { get; init; } = "http://localhost:9000";
    public string Region { get; init; } = "us-east-1";
    public string BucketName { get; init; } = "workshop-files";
    public string AccessKey { get; init; } = "workshopadmin";
    public string SecretKey { get; init; } = "workshoppassword";
    public bool ForcePathStyle { get; init; } = true;
    public int PresignedUrlExpiryMinutes { get; init; } = 10;
}
