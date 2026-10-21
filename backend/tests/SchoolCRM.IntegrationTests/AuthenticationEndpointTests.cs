using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SchoolCRM.Application.Authentication;
using SchoolCRM.Infrastructure.Identity;
using SchoolCRM.Infrastructure.Persistence;
using Xunit;
using static SchoolCRM.IntegrationTests.AuthenticationTestClient;

namespace SchoolCRM.IntegrationTests;

public sealed class AuthenticationEndpointTests
{
    [Theory]
    [InlineData("203.0.113.5", "203.0.113.5", true)]
    [InlineData("203.0.113.6", "203.0.113.5", false)]
    [InlineData("203.0.113.5", null, false)]
    [InlineData(null, "203.0.113.5", false)]
    public async Task ProductionAcceptsForwardedHttpsOnlyFromConfiguredDirectProxy(string? remotePeer, string? knownProxy, bool trusted)
    {
        var unavailable = new NpgsqlConnectionStringBuilder
        {
            Host = "127.0.0.1", Port = 1, Database = "unused_test_database", Username = "unused_test_user",
            Password = Guid.NewGuid().ToString("N"), Timeout = 1, CommandTimeout = 1
        };
        await using var factory = new AuthenticationTestFactory(unavailable.ConnectionString, "Production",
            remotePeer: remotePeer, knownProxy: knownProxy);
        using var client = factory.CreateBrowser();
        client.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "192.0.2.123");
        using var response = await client.GetAsync("/api/auth/csrf");
        Assert.Equal(trusted ? HttpStatusCode.OK : HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        if (trusted)
        {
            var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"));
            Assert.Contains("; secure", cookie, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
            var token = await response.Content.ReadFromJsonAsync<TestCsrfToken>();
            Assert.NotNull(token);
            Assert.False(string.IsNullOrWhiteSpace(token.RequestToken));
        }
        else
        {
            Assert.False(response.Headers.Contains("Set-Cookie"));
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        }
    }

    [Fact]
    public async Task MalformedLoginJsonReturnsSafeProblemDetailsInDevelopment()
    {
        var unavailable = new NpgsqlConnectionStringBuilder
        {
            Host = "127.0.0.1", Port = 1, Database = "unused_test_database", Username = "unused_test_user",
            Password = Guid.NewGuid().ToString("N"), Timeout = 1, CommandTimeout = 1
        };
        await using var factory = new AuthenticationTestFactory(unavailable.ConnectionString);
        using var client = factory.CreateBrowser();
        var csrf = await GetCsrfAsync(client);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = new StringContent("{\"userName\":\"fictional\",\"password\":\"Test-sensitive-marker\"", Encoding.UTF8, "application/json")
        };
        request.Headers.Add(csrf.HeaderName, csrf.RequestToken);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var text = await response.Content.ReadAsStringAsync();
        using var body = JsonDocument.Parse(text);
        Assert.Equal(400, body.RootElement.GetProperty("status").GetInt32());
        Assert.DoesNotContain("Test-sensitive-marker", text);
        Assert.DoesNotContain("Exception", text);
        Assert.DoesNotContain("StackTrace", text, StringComparison.OrdinalIgnoreCase);
    }

    [PostgreSqlFact]
    public async Task LoginReturnsOnlyPublicEmployeeFieldsAndSetsSessionCookie()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var account = await database.CreateUserAsync(AppRoles.Admin, AppRoles.Teacher);
        using var client = database.Factory.CreateBrowser();
        using var response = await LoginAsync(client, account);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        await AssertPublicUserAsync(response, account, AppRoles.Admin, AppRoles.Teacher);
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"), x => x.StartsWith("SchoolCRM.Auth=", StringComparison.Ordinal));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("; secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("expires=", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [PostgreSqlFact]
    public async Task CurrentUserRequiresAuthenticationAndReturnsPersistedUserAndRoles()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var account = await database.CreateUserAsync(AppRoles.Manager);
        using var client = database.Factory.CreateBrowser();
        using var anonymous = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Null(anonymous.Headers.Location);
        using var login = await LoginAsync(client, account);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var response = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await AssertPublicUserAsync(response, account, AppRoles.Manager);
    }

    [PostgreSqlFact]
    public async Task WrongPasswordAndUnknownUserReturnTheSameGenericProblem()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var account = await database.CreateUserAsync(AppRoles.Teacher);
        using var client = database.Factory.CreateBrowser();
        using var wrong = await LoginAsync(client, account, password: "Incorrect-test-password!9aA");
        using var unknown = await LoginAsync(client, account with { UserName = "unknown_" + Guid.NewGuid().ToString("N") });
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        Assert.Equal("application/problem+json", wrong.Content.Headers.ContentType?.MediaType);
        using var wrongJson = JsonDocument.Parse(await wrong.Content.ReadAsStringAsync());
        using var unknownJson = JsonDocument.Parse(await unknown.Content.ReadAsStringAsync());
        foreach (var property in new[] { "title", "status", "type" })
            Assert.Equal(wrongJson.RootElement.GetProperty(property).ToString(), unknownJson.RootElement.GetProperty(property).ToString());
        Assert.DoesNotContain(account.UserName, await wrong.Content.ReadAsStringAsync());
        Assert.False(wrong.Headers.TryGetValues("Set-Cookie", out var cookies) && cookies.Any(x => x.StartsWith("SchoolCRM.Auth=")));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [PostgreSqlFact]
    public async Task LogoutRemovesBrowserAuthenticationAndRejectsAnonymousRequests()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var account = await database.CreateUserAsync(AppRoles.Teacher);
        using var client = database.Factory.CreateBrowser();
        using var anonymous = await LogoutAsync(client);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        using var login = await LoginAsync(client, account);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var logout = await LogoutAsync(client);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [PostgreSqlTheory]
    [InlineData("admin", true, false, false)]
    [InlineData("manager", false, true, false)]
    [InlineData("teacher", false, false, true)]
    [InlineData("combined", true, true, false)]
    public async Task RolePoliciesRequireTheirOwnRolesIncludingForAdmin(string kind, bool admin, bool manager, bool teacher)
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var roles = kind switch
        {
            "admin" => new[] { AppRoles.Admin },
            "manager" => new[] { AppRoles.Manager },
            "teacher" => new[] { AppRoles.Teacher },
            _ => [AppRoles.Admin, AppRoles.Manager]
        };
        var account = await database.CreateUserAsync(roles);
        using var client = database.Factory.CreateBrowser();
        using var anonymous = await client.GetAsync("/__tests/roles/admin");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        using var login = await LoginAsync(client, account);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        foreach (var (role, allowed) in new[] { ("admin", admin), ("manager", manager), ("teacher", teacher) })
        {
            using var response = await client.GetAsync("/__tests/roles/" + role);
            Assert.Equal(allowed ? HttpStatusCode.OK : HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Null(response.Headers.Location);
        }
    }

    [PostgreSqlTheory]
    [InlineData("login", false)]
    [InlineData("login", true)]
    [InlineData("logout", false)]
    [InlineData("logout", true)]
    public async Task StateChangingEndpointsRejectMissingOrInvalidCsrf(string operation, bool invalidToken)
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var account = await database.CreateUserAsync(AppRoles.Teacher);
        using var client = database.Factory.CreateBrowser();
        if (operation == "logout")
        {
            using var login = await LoginAsync(client, account);
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        }
        await GetCsrfAsync(client);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/" + operation);
        if (operation == "login") request.Content = JsonContent.Create(new { account.UserName, account.Password });
        if (invalidToken) request.Headers.Add("X-CSRF-TOKEN", "invalid-test-token");
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var me = await client.GetAsync("/api/auth/me");
        Assert.Equal(operation == "logout" ? HttpStatusCode.OK : HttpStatusCode.Unauthorized, me.StatusCode);
    }

    [PostgreSqlFact]
    public async Task CsrfTokenFromAnotherBrowserIsRejected()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var account = await database.CreateUserAsync(AppRoles.Teacher);
        using var first = database.Factory.CreateBrowser();
        using var second = database.Factory.CreateBrowser();
        var firstToken = await GetCsrfAsync(first);
        await GetCsrfAsync(second);
        using var response = await LoginAsync(second, account, csrf: firstToken);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await second.GetAsync("/api/auth/me")).StatusCode);
    }

    [PostgreSqlFact]
    public async Task AnonymousCsrfTokenCannotBeReusedAfterLogin()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var account = await database.CreateUserAsync(AppRoles.Teacher);
        using var client = database.Factory.CreateBrowser();
        var anonymousToken = await GetCsrfAsync(client);
        using var login = await LoginAsync(client, account, csrf: anonymousToken);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var rejected = await LogoutAsync(client, anonymousToken);
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        using var accepted = await LogoutAsync(client);
        Assert.Equal(HttpStatusCode.NoContent, accepted.StatusCode);
    }

    [PostgreSqlTheory]
    [InlineData("", "some-password")]
    [InlineData("   ", "some-password")]
    [InlineData("fictional", "")]
    [InlineData(null, null)]
    public async Task LoginValidatesRequiredFields(string? userName, string? password)
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        using var client = database.Factory.CreateBrowser();
        var csrf = await GetCsrfAsync(client);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new { userName, password })
        };
        request.Headers.Add(csrf.HeaderName, csrf.RequestToken);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(body.RootElement.TryGetProperty("errors", out _));
    }

    [PostgreSqlFact]
    public async Task LoginRejectsExcessivelyLongInput()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        using var client = database.Factory.CreateBrowser();
        var account = new TestAccount(Guid.NewGuid(), new string('a', 257), "Вымышленный сотрудник", new string('b', 1025));
        using var response = await LoginAsync(client, account);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [PostgreSqlFact]
    public async Task RepeatedWrongPasswordsLockThePersistedAccount()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var account = await database.CreateUserAsync(AppRoles.Teacher);
        using var client = database.Factory.CreateBrowser();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            using var response = await LoginAsync(client, account, password: "Wrong-test-password!9aA");
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
        await using (var scope = database.Factory.Services.CreateAsyncScope())
        {
            var user = await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByIdAsync(account.Id.ToString());
            Assert.NotNull(user);
            Assert.NotNull(user.LockoutEnd);
            Assert.True(user.LockoutEnd > DateTimeOffset.UtcNow);
        }
        using var correctPasswordWhileLocked = await LoginAsync(client, account);
        Assert.Equal(HttpStatusCode.Unauthorized, correctPasswordWhileLocked.StatusCode);
    }

    [PostgreSqlFact]
    public async Task LoginRateLimitAlsoAppliesToUnknownUsernames()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        using var client = database.Factory.CreateBrowser();
        var csrf = await GetCsrfAsync(client);
        for (var attempt = 0; attempt < 20; attempt++)
        {
            var unknown = new TestAccount(Guid.NewGuid(), "unknown_" + Guid.NewGuid().ToString("N"), "Вымышленный сотрудник", "Unknown-test-password!9aA");
            using var response = await LoginAsync(client, unknown, csrf: csrf);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
        var another = new TestAccount(Guid.NewGuid(), "unknown_" + Guid.NewGuid().ToString("N"), "Вымышленный сотрудник", "Unknown-test-password!9aA");
        using var limited = await LoginAsync(client, another, csrf: csrf);
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Equal("application/problem+json", limited.Content.Headers.ContentType?.MediaType);
    }

    [PostgreSqlFact]
    public async Task IdentityUsersAndRoleMembershipAreStoredInPostgreSql()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var account = await database.CreateUserAsync(AppRoles.Admin, AppRoles.Teacher);
        await using var scope = database.Factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Contains("Npgsql", context.Database.ProviderName!);
        var persisted = await context.Users.AsNoTracking().SingleAsync(x => x.Id == account.Id);
        Assert.Equal(account.UserName, persisted.UserName);
        Assert.Equal(account.DisplayName, persisted.DisplayName);
        Assert.NotNull(persisted.PasswordHash);
        Assert.NotEqual(account.Password, persisted.PasswordHash);
        Assert.Equal(2, await context.UserRoles.CountAsync(x => x.UserId == account.Id));
    }

    [PostgreSqlFact]
    public async Task InitializingRolesAndAdminTwicePreservesOneAccountAndOriginalPassword()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var userName = "initial_" + Guid.NewGuid().ToString("N");
        var password = "Initial-only-" + Guid.NewGuid().ToString("N") + "!9aA";
        var displayName = "Вымышленный администратор";
        await using (var scope = database.Factory.Services.CreateAsyncScope())
        {
            var initializer = scope.ServiceProvider.GetRequiredService<IdentityInitializer>();
            await initializer.InitializeRolesAsync(CancellationToken.None);
            await initializer.InitializeRolesAsync(CancellationToken.None);
            Assert.True(await initializer.InitializeAdminAsync(userName, displayName, password, CancellationToken.None));
            Assert.False(await initializer.InitializeAdminAsync(userName.ToUpperInvariant(), displayName, "Other-only-password!9aA", CancellationToken.None));
        }
        await using (var scope = database.Factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(3, await context.Roles.CountAsync());
            Assert.Equal(1, await context.Users.CountAsync());
            Assert.Equal(1, await context.UserRoles.CountAsync());
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = await users.FindByNameAsync(userName);
            Assert.NotNull(user);
            Assert.True(await users.CheckPasswordAsync(user, password));
            Assert.False(await users.CheckPasswordAsync(user, "Other-only-password!9aA"));
            Assert.True(await users.IsInRoleAsync(user, AppRoles.Admin));
        }
    }

    [PostgreSqlFact]
    public async Task InitialAdminDoesNotPromoteExistingUsersOrCreateAnotherAdmin()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var teacher = await database.CreateUserAsync(AppRoles.Teacher);
        await using var scope = database.Factory.Services.CreateAsyncScope();
        var initializer = scope.ServiceProvider.GetRequiredService<IdentityInitializer>();
        await Assert.ThrowsAsync<InvalidOperationException>(() => initializer.InitializeAdminAsync(teacher.UserName, teacher.DisplayName, teacher.Password));
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await context.Users.CountAsync());
        Assert.True(await initializer.InitializeAdminAsync("initial_" + Guid.NewGuid().ToString("N"), "Вымышленный администратор", "Initial-only-password!9aA"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => initializer.InitializeAdminAsync("another_" + Guid.NewGuid().ToString("N"), "Другой вымышленный администратор", "Initial-only-password!9aA"));
        Assert.Equal(2, await context.Users.CountAsync());
    }

    [PostgreSqlFact]
    public async Task AuthenticationCookieSurvivesApplicationRecreationWithPersistedProtectionKeys()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var account = await database.CreateUserAsync(AppRoles.Teacher);
        string cookie;
        using (var first = database.Factory.CreateBrowser())
        {
            using var login = await LoginAsync(first, account);
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
            cookie = Assert.Single(login.Headers.GetValues("Set-Cookie"), x => x.StartsWith("SchoolCRM.Auth=", StringComparison.Ordinal)).Split(';')[0];
        }
        Assert.NotEmpty(Directory.GetFiles(database.KeysPath, "key-*.xml"));
        // A separate service provider must load the key ring from disk rather than memory.
        await using var recreated = new AuthenticationTestFactory(database.ConnectionString, keysPath: database.KeysPath);
        using var second = recreated.CreateBrowser(handleCookies: false);
        second.DefaultRequestHeaders.Add("Cookie", cookie);
        using var me = await second.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        await AssertPublicUserAsync(me, account, AppRoles.Teacher);
    }

    [PostgreSqlFact]
    public async Task ProductionCookiesRequireHttpsAndProtectionKeysAreEncryptedAtRest()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var account = await database.CreateUserAsync(AppRoles.Admin);
        await using var production = new AuthenticationTestFactory(database.ConnectionString, "Production");
        using var http = production.CreateBrowser();
        using var rejected = await http.GetAsync("/api/auth/csrf");
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        http.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");
        http.DefaultRequestHeaders.Add("X-Forwarded-For", "192.0.2.123");
        using var spoofed = await http.GetAsync("/api/auth/csrf");
        Assert.Equal(HttpStatusCode.BadRequest, spoofed.StatusCode);
        Assert.False(spoofed.Headers.Contains("Set-Cookie"));
        using var https = production.CreateBrowser(https: true);
        using var csrfResponse = await https.GetAsync("/api/auth/csrf");
        Assert.Equal(HttpStatusCode.OK, csrfResponse.StatusCode);
        var antiforgeryCookie = Assert.Single(csrfResponse.Headers.GetValues("Set-Cookie"));
        Assert.Contains("; secure", antiforgeryCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", antiforgeryCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", antiforgeryCookie, StringComparison.OrdinalIgnoreCase);
        using var login = await LoginAsync(https, account);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var cookie = Assert.Single(login.Headers.GetValues("Set-Cookie"), x => x.StartsWith("SchoolCRM.Auth=", StringComparison.Ordinal));
        Assert.Contains("; secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        var files = Directory.GetFiles(production.KeysPath, "key-*.xml");
        Assert.NotEmpty(files);
        foreach (var file in files) Assert.Contains("encryptedSecret", await File.ReadAllTextAsync(file));
    }

    [PostgreSqlFact]
    public async Task PublicRegistrationIsNotMappedInTheApi()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        using var client = database.Factory.CreateBrowser();
        foreach (var route in new[] { "/api/auth/register", "/api/register" })
        {
            using var response = await client.PostAsJsonAsync(route, new { userName = "fictional", password = "Unused-test-password!9aA" });
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
    }

    private static async Task AssertPublicUserAsync(HttpResponseMessage response, TestAccount account, params string[] roles)
    {
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(new[] { "displayName", "id", "mustChangePassword", "roles", "userName" }, body.RootElement.EnumerateObject().Select(x => x.Name).Order().ToArray());
        Assert.False(body.RootElement.GetProperty("mustChangePassword").GetBoolean());
        Assert.Equal(account.Id, body.RootElement.GetProperty("id").GetGuid());
        Assert.Equal(account.UserName, body.RootElement.GetProperty("userName").GetString());
        Assert.Equal(account.DisplayName, body.RootElement.GetProperty("displayName").GetString());
        Assert.Equal(roles.Order().ToArray(), body.RootElement.GetProperty("roles").EnumerateArray().Select(x => x.GetString()!).Order().ToArray());
    }
}
