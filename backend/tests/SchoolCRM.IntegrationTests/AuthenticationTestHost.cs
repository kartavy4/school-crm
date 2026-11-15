using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SchoolCRM.Api.Authentication;
using SchoolCRM.Application.Authentication;
using SchoolCRM.Infrastructure.Identity;
using SchoolCRM.Infrastructure.Persistence;
using Xunit;

namespace SchoolCRM.IntegrationTests;

internal sealed class AuthenticationTestFactory : WebApplicationFactory<Program>
{
    private readonly string temporaryDirectory = Path.Combine(Path.GetTempPath(), "schoolcrm-auth-host-" + Guid.NewGuid().ToString("N"));
    private readonly string connectionString;
    private readonly string environment;
    private readonly string? sharedKeysPath;
    private readonly string? remotePeer;
    private readonly string? knownProxy;
    private readonly DateTime? fixedUtcNow;

    public AuthenticationTestFactory(string connectionString, string environment = "Development", string? keysPath = null,
        string? remotePeer = null, string? knownProxy = null, DateTime? fixedUtcNow = null)
    {
        this.connectionString = connectionString;
        this.environment = environment;
        sharedKeysPath = keysPath;
        this.remotePeer = remotePeer;
        this.knownProxy = knownProxy;
        this.fixedUtcNow = fixedUtcNow;
        Directory.CreateDirectory(temporaryDirectory);
    }

    public string KeysPath => sharedKeysPath ?? Path.Combine(temporaryDirectory, "keys");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        builder.UseSetting("ConnectionStrings:SchoolCrm", connectionString);
        builder.UseSetting("DataProtection:KeysPath", KeysPath);
        if (knownProxy is not null) builder.UseSetting("ReverseProxy:KnownProxies:0", knownProxy);
        if (environment != "Development")
        {
            using var rsa = RSA.Create(2048);
            var request = new CertificateRequest("CN=SchoolCRM isolated integration test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(1));
            var certificatePath = Path.Combine(temporaryDirectory, "protection.pfx");
            File.WriteAllBytes(certificatePath, certificate.Export(X509ContentType.Pfx));
            builder.UseSetting("DataProtection:CertificatePath", certificatePath);
        }
        builder.ConfigureServices(services =>
        {
            services.AddSingleton<IStartupFilter>(new TestRemotePeer(remotePeer));
            services.AddTransient<IStartupFilter, TestRoleEndpoints>();
            if (fixedUtcNow is { } instant)
            {
                // A fixed school clock makes the calendar day of the tests independent of the moment of the run.
                services.AddSingleton(provider => new SchoolCRM.Application.Tasks.SchoolCalendar(
                    new FixedTimeProvider(instant),
                    TimeZoneInfo.FindSystemTimeZoneById(
                        provider.GetRequiredService<IConfiguration>()["SchoolTimeZone"]
                        ?? throw new InvalidOperationException("SchoolTimeZone is not configured."))));
            }
        });
    }

    public HttpClient CreateBrowser(bool https = false, bool handleCookies = true) => CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri(https ? "https://localhost" : "http://localhost"),
        AllowAutoRedirect = false,
        HandleCookies = handleCookies
    });

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        if (Directory.Exists(temporaryDirectory)) Directory.Delete(temporaryDirectory, recursive: true);
    }

    // These probes exist only in the test host, never in the deployed API.
    private sealed class TestRemotePeer(string? peer) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, continuation) =>
            {
                context.Connection.RemoteIpAddress = peer is null ? null : IPAddress.Parse(peer);
                return continuation(context);
            });
            next(app);
        };
    }

    private sealed class TestRoleEndpoints : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Map("/__tests/roles", branch =>
            {
                branch.UseRouting();
                branch.UseAuthentication();
                branch.UseAuthorization();
                branch.UseEndpoints(endpoints =>
                {
                    endpoints.MapGet("/admin", () => "allowed").RequireAuthorization(AuthorizationPolicies.Admin);
                    endpoints.MapGet("/manager", () => "allowed").RequireAuthorization(AuthorizationPolicies.Manager);
                    endpoints.MapGet("/teacher", () => "allowed").RequireAuthorization(AuthorizationPolicies.Teacher);
                });
            });
            next(app);
        };
    }
}

internal sealed class AuthenticationTestDatabase : IAsyncDisposable
{
    private readonly string adminConnectionString;
    private readonly string databaseName;
    private readonly string temporaryDirectory;

    private AuthenticationTestDatabase(string adminConnectionString, string connectionString, string databaseName,
        DateTime? fixedUtcNow = null)
    {
        this.adminConnectionString = adminConnectionString;
        this.databaseName = databaseName;
        ConnectionString = connectionString;
        temporaryDirectory = Path.Combine(Path.GetTempPath(), "schoolcrm-auth-db-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temporaryDirectory);
        Factory = new AuthenticationTestFactory(connectionString, keysPath: KeysPath, fixedUtcNow: fixedUtcNow);
    }

    public string ConnectionString { get; }
    public string KeysPath => Path.Combine(temporaryDirectory, "keys");
    public AuthenticationTestFactory Factory { get; }

    public static async Task<AuthenticationTestDatabase> CreateAsync(DateTime? fixedUtcNow = null)
    {
        var configured = PostgreSqlTestConfiguration.GetConnectionString()
            ?? throw new InvalidOperationException("PostgreSQL test connection is required.");
        var databaseName = "schoolcrm_auth_test_" + Guid.NewGuid().ToString("N");
        var admin = new NpgsqlConnectionStringBuilder(configured) { Database = "postgres", Pooling = false, CommandTimeout = 30 };
        var isolated = new NpgsqlConnectionStringBuilder(configured) { Database = databaseName, CommandTimeout = 30 };
        await using (var connection = new NpgsqlConnection(admin.ConnectionString))
        {
            await connection.OpenAsync();
            // The identifier is generated here, never taken from configuration or user input.
            await using var command = new NpgsqlCommand($"CREATE DATABASE \"{databaseName}\"", connection);
            await command.ExecuteNonQueryAsync();
        }

        var database = new AuthenticationTestDatabase(admin.ConnectionString, isolated.ConnectionString, databaseName, fixedUtcNow);
        try
        {
            await using var scope = database.Factory.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
            await scope.ServiceProvider.GetRequiredService<IdentityInitializer>().InitializeRolesAsync(CancellationToken.None);
            return database;
        }
        catch
        {
            await database.DisposeAsync();
            throw;
        }
    }

    public async Task<TestAccount> CreateUserAsync(params string[] roles)
    {
        var name = "fictional_" + Guid.NewGuid().ToString("N");
        var password = "Test-only-" + Guid.NewGuid().ToString("N") + "!9aA";
        var user = new ApplicationUser { UserName = name, DisplayName = "Вымышленный сотрудник", LockoutEnabled = true };
        await using var scope = Factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.True((await users.CreateAsync(user, password)).Succeeded);
        if (roles.Length > 0) Assert.True((await users.AddToRolesAsync(user, roles)).Succeeded);
        return new TestAccount(user.Id, name, user.DisplayName, password);
    }

    public async ValueTask DisposeAsync()
    {
        await Factory.DisposeAsync();
        // Drop only the random database created by this instance. The configured database is never modified.
        if (!databaseName.StartsWith("schoolcrm_auth_test_", StringComparison.Ordinal) || databaseName.Length != "schoolcrm_auth_test_".Length + 32)
            throw new InvalidOperationException("Refusing to remove a database outside this isolated test.");
        NpgsqlConnection.ClearPool(new NpgsqlConnection(ConnectionString));
        await using var connection = new NpgsqlConnection(adminConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"DROP DATABASE \"{databaseName}\" WITH (FORCE)", connection);
        await command.ExecuteNonQueryAsync();
        Directory.Delete(temporaryDirectory, recursive: true);
    }
}

/// <summary>A server clock that always returns the same UTC instant.</summary>
internal sealed class FixedTimeProvider(DateTime utcNow) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => new(utcNow, TimeSpan.Zero);
}

internal sealed record TestAccount(Guid Id, string UserName, string DisplayName, string Password);
internal sealed record TestCsrfToken(string RequestToken, string HeaderName);

internal static class AuthenticationTestClient
{
    public static async Task<TestCsrfToken> GetCsrfAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/auth/csrf");
        response.EnsureSuccessStatusCode();
        Assert.True(response.Headers.CacheControl?.NoStore);
        var token = (await response.Content.ReadFromJsonAsync<TestCsrfToken>())!;
        Assert.Equal("X-CSRF-TOKEN", token.HeaderName);
        Assert.False(string.IsNullOrWhiteSpace(token.RequestToken));
        return token;
    }

    public static async Task<HttpResponseMessage> LoginAsync(HttpClient client, TestAccount account, string? password = null, TestCsrfToken? csrf = null)
    {
        csrf ??= await GetCsrfAsync(client);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new { account.UserName, Password = password ?? account.Password })
        };
        request.Headers.Add(csrf.HeaderName, csrf.RequestToken);
        return await client.SendAsync(request);
    }

    public static async Task<HttpResponseMessage> LogoutAsync(HttpClient client, TestCsrfToken? csrf = null)
    {
        csrf ??= await GetCsrfAsync(client);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout");
        request.Headers.Add(csrf.HeaderName, csrf.RequestToken);
        return await client.SendAsync(request);
    }
}

public sealed class PostgreSqlTheoryAttribute : TheoryAttribute
{
    public PostgreSqlTheoryAttribute()
    {
        if (PostgreSqlTestConfiguration.GetConnectionString() is null)
            Skip = "Для реального PostgreSQL-теста настройте тестовое подключение (см. README).";
    }
}
