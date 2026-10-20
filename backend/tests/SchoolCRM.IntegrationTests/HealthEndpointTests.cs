using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;
using Xunit;

namespace SchoolCRM.IntegrationTests;

public sealed class HealthEndpointTests
{
    private static WebApplicationFactory<Program> CreateFactory(string? connectionString = null, string environment = "Production")
    {
        var unavailableDatabase = new NpgsqlConnectionStringBuilder
        {
            Host = "127.0.0.1", Port = 1, Database = "foundation_test", Username = "foundation_test",
            Password = Guid.NewGuid().ToString("N"), Timeout = 1, CommandTimeout = 1
        };
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.UseSetting("ConnectionStrings:SchoolCrm", connectionString ?? unavailableDatabase.ConnectionString);
        });
    }

    [Fact]
    public async Task LivenessDoesNotRequirePostgreSql()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/api/health/live");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("healthy", body.RootElement.GetProperty("serviceStatus").GetString());
        Assert.Empty(body.RootElement.GetProperty("checks").EnumerateObject());
    }

    [Fact]
    public async Task ReadinessReturnsSafeProblemDetailsWhenPostgreSqlIsUnavailable()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/api/health/ready");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var text = await response.Content.ReadAsStringAsync();
        using var body = JsonDocument.Parse(text);
        Assert.Equal(503, body.RootElement.GetProperty("status").GetInt32());
        Assert.Equal("unhealthy", body.RootElement.GetProperty("checks").GetProperty("postgresql").GetString());
        Assert.DoesNotContain("127.0.0.1", text);
        Assert.DoesNotContain("Password", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Exception", text);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/health/live")).StatusCode);
    }

    [Theory]
    [InlineData("/api/does-not-exist", "application/json")]
    [InlineData("/api/does-not-exist", "text/html")]
    [InlineData("/api/openapi/v1.json", "application/json")]
    public async Task UnknownOrProductionOnlyRoutesReturnProblemDetails(string path, string accept)
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("Accept", accept);
        using var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(404, JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task HealthEndpointsRejectStateChangingMethods()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();
        using var response = await client.PostAsync("/api/health/live", null);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }

    [Fact]
    public async Task OpenApiIsAvailableInDevelopment()
    {
        await using var factory = CreateFactory(environment: "Development");
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/api/openapi/v1.json");
        response.EnsureSuccessStatusCode();
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(body.RootElement.GetProperty("paths").TryGetProperty("/api/health/ready", out _));
    }

    [PostgreSqlFact]
    public async Task ReadinessConnectsToRealPostgreSqlWithoutBusinessTables()
    {
        var connectionString = PostgreSqlTestConfiguration.GetConnectionString()!;
        await using var factory = CreateFactory(connectionString);
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/api/health/ready");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("healthy", body.RootElement.GetProperty("checks").GetProperty("postgresql").GetString());
    }
}

public sealed class PostgreSqlFactAttribute : FactAttribute
{
    public PostgreSqlFactAttribute()
    {
        if (PostgreSqlTestConfiguration.GetConnectionString() is null)
        {
            Skip = "Для реального PostgreSQL-теста настройте тестовое подключение (см. README).";
        }
    }
}

internal static class PostgreSqlTestConfiguration
{
    public static string? GetConnectionString()
    {
        var connectionString = Environment.GetEnvironmentVariable("SCHOOLCRM_TEST_CONNECTION_STRING");
        if (!string.IsNullOrWhiteSpace(connectionString)) return connectionString;

        var host = Environment.GetEnvironmentVariable("SCHOOLCRM_TEST_DB_HOST");
        if (string.IsNullOrWhiteSpace(host)) return null;

        return new NpgsqlConnectionStringBuilder
        {
            Host = host,
            Database = Environment.GetEnvironmentVariable("POSTGRES_DB"),
            Username = Environment.GetEnvironmentVariable("POSTGRES_USER"),
            Password = Environment.GetEnvironmentVariable("POSTGRES_PASSWORD"),
            Timeout = 3,
            CommandTimeout = 3
        }.ConnectionString;
    }
}
