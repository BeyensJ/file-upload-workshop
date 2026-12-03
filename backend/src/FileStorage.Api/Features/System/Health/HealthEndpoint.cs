using FastEndpoints;

namespace FileStorage.Api.Features.System.Health;

public sealed record HealthResponse(string Status, DateTimeOffset TimestampUtc);

public sealed class HealthEndpoint(TimeProvider timeProvider) : EndpointWithoutRequest<HealthResponse>
{
    public override void Configure()
    {
        Get("/health");
        AllowAnonymous();
        Summary(s => s.Summary = "Health check verifying API readiness.");
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        await Send.OkAsync(new HealthResponse("Healthy", timeProvider.GetUtcNow()), ct);
    }
}
