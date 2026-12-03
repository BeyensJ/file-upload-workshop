using FastEndpoints;
using FastEndpoints.Swagger;
using FileStorage.Api.Middleware;
using FileStorage.Domain.Files.ValueObjects;
using FileStorage.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Allow streaming uploads up to the Domain FileSize limit (100 MB)
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = FileSize.MaxBytes + (1024 * 1024);
});

var allowedOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>() ?? ["http://localhost:4200"];

builder.Services.AddCors(options =>
{
    options.AddPolicy("WorkshopFrontend", policy =>
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod()
              .WithExposedHeaders("Content-Disposition"));
});

builder.Services.AddInfrastructure(builder.Configuration);

builder.Services
    .AddFastEndpoints()
    .SwaggerDocument(o =>
    {
        o.DocumentSettings = s =>
        {
            s.Title = "FileStorage Workshop API";
            s.Version = "v1";
            s.Description = "DDD + Clean Architecture + FastEndpoints Vertical Slices with MinIO S3 & SQLite";
        };
    });

var app = builder.Build();

await app.Services.InitializeInfrastructureAsync();

app.UseMiddleware<DomainExceptionMiddleware>();
app.UseCors("WorkshopFrontend");

app.UseFastEndpoints(c =>
{
    c.Endpoints.RoutePrefix = "api";
});

app.UseSwaggerGen();

app.Run();

public partial class Program;
