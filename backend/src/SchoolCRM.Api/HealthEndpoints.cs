using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace SchoolCRM.Api;

public static class HealthEndpoints
{
    public static void MapFoundationHealthChecks(this WebApplication app)
    {
        app.MapGet("/api/health/live", (HttpContext context, HealthCheckService service, CancellationToken token) =>
                CheckAsync(context, service, false, token))
            .WithSummary("Проверка работы API")
            .Produces<HealthResponse>();

        app.MapGet("/api/health/ready", (HttpContext context, HealthCheckService service, CancellationToken token) =>
                CheckAsync(context, service, true, token))
            .WithSummary("Проверка готовности API и PostgreSQL")
            .Produces<HealthResponse>()
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
    }

    private static async Task<IResult> CheckAsync(
        HttpContext context, HealthCheckService service, bool checkDependencies, CancellationToken token)
    {
        context.Response.Headers.CacheControl = "no-store";
        var report = await service.CheckHealthAsync(
            registration => checkDependencies && registration.Tags.Contains("ready"), token);
        var checks = report.Entries.ToDictionary(entry => entry.Key, entry =>
            entry.Value.Status == HealthStatus.Healthy ? "healthy" : "unhealthy");

        if (report.Status == HealthStatus.Healthy)
        {
            return Results.Ok(new HealthResponse("healthy", checks));
        }

        return Results.Problem(
            title: "Сервис временно недоступен.",
            statusCode: StatusCodes.Status503ServiceUnavailable,
            extensions: new Dictionary<string, object?>
            {
                ["serviceStatus"] = "unhealthy",
                ["checks"] = checks
            });
    }
}

public sealed record HealthResponse(string ServiceStatus, IReadOnlyDictionary<string, string> Checks);
