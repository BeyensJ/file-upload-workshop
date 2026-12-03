using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Util;
using FileStorage.Application.Files;
using FileStorage.Application.Storage;
using FileStorage.Infrastructure.BackgroundJobs;
using FileStorage.Infrastructure.Persistence;
using FileStorage.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FileStorage.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddSingleton(TimeProvider.System);

        services.Configure<S3StorageOptions>(
            configuration.GetSection(S3StorageOptions.SectionName));

        services.AddSingleton<IAmazonS3>(sp =>
        {
            var opts = sp.GetRequiredService<IOptions<S3StorageOptions>>().Value;
            var credentials = new BasicAWSCredentials(opts.AccessKey, opts.SecretKey);
            var s3Config = new AmazonS3Config
            {
                ServiceURL = opts.ServiceUrl,
                ForcePathStyle = opts.ForcePathStyle,
                AuthenticationRegion = opts.Region
            };

            return new AmazonS3Client(credentials, s3Config);
        });

        services.AddScoped<IBlobStorage, S3BlobStorage>();

        var connectionString = configuration.GetConnectionString("Database")
            ?? "Data Source=filestorage.db";

        services.AddDbContext<AppDbContext>(options =>
            options.UseSqlite(connectionString));

        services.AddScoped<IStoredFileRepository, StoredFileRepository>();
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<AppDbContext>());

        services.AddHostedService<AbandonedUploadCleanupService>();

        return services;
    }

    public static async Task InitializeInfrastructureAsync(
        this IServiceProvider services,
        CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.EnsureCreatedAsync(ct);

        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>()
            .CreateLogger("InfrastructureStartup");
        var s3 = scope.ServiceProvider.GetRequiredService<IAmazonS3>();
        var opts = scope.ServiceProvider.GetRequiredService<IOptions<S3StorageOptions>>().Value;

        try
        {
            var exists = await AmazonS3Util.DoesS3BucketExistV2Async(s3, opts.BucketName);
            if (!exists)
            {
                await s3.PutBucketAsync(opts.BucketName, ct);
                logger.LogInformation("Created S3 bucket '{BucketName}' on {ServiceUrl}.", opts.BucketName, opts.ServiceUrl);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                "MinIO/S3 at {ServiceUrl} is not reachable yet ({Message}). Start Docker with 'docker compose up -d' before uploading files.",
                opts.ServiceUrl,
                ex.Message);
        }
    }
}
