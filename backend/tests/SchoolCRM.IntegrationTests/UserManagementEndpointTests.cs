using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using SchoolCRM.Application.Authentication;
using SchoolCRM.Application.Users;
using SchoolCRM.Infrastructure.Identity;
using SchoolCRM.Infrastructure.Persistence;
using Xunit;
using static SchoolCRM.IntegrationTests.AuthenticationTestClient;

namespace SchoolCRM.IntegrationTests;

public sealed class UserManagementEndpointTests
{
    [PostgreSqlTheory]
    [InlineData(null, 401)]
    [InlineData(AppRoles.Teacher, 403)]
    [InlineData(AppRoles.Manager, 403)]
    public async Task EveryUserEndpointRequiresAdmin(string? role, int expected)
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        using var client = database.Factory.CreateBrowser();
        if (role is not null) (await LoginAsync(client, await database.CreateUserAsync(role))).EnsureSuccessStatusCode();
        foreach (var (method, path, body) in Operations(Guid.NewGuid()))
        {
            using var response = await SendAsync(client, method, path, body);
            Assert.Equal(expected, (int)response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            Assert.True(response.Headers.CacheControl?.NoStore);
        }
    }

    [PostgreSqlFact]
    public async Task AdminCanCreateGetSearchFilterAndPageUsersWithoutIdentitySecrets()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        using var admin = await AdminAsync(database);
        var first = await CreateAsync(admin, "alpha_teacher", "Вымышленная Анна", AppRoles.Teacher);
        await CreateAsync(admin, "beta_manager", "Вымышленный Борис", AppRoles.Manager);
        await CreateAsync(admin, "gamma_multi", "Вымышленная Анна", AppRoles.Manager, AppRoles.Teacher);
        using var list = await admin.GetAsync("/api/users?search=ALPHA&pageSize=1");
        list.EnsureSuccessStatusCode();
        var page = (await list.Content.ReadFromJsonAsync<UserPage>())!;
        Assert.Equal(1, page.TotalCount);
        Assert.Equal(first.User.Id, Assert.Single(page.Items).Id);
        Assert.Equal(1, page.PageSize);
        Assert.True(list.Headers.CacheControl?.NoStore);

        var byName = (await admin.GetFromJsonAsync<UserPage>("/api/users?search=" + Uri.EscapeDataString("анна")))!;
        Assert.Equal(2, byName.TotalCount);
        var byRole = (await admin.GetFromJsonAsync<UserPage>("/api/users?role=Manager&isActive=true&pageSize=1"))!;
        Assert.Equal(2, byRole.TotalCount);
        Assert.Equal("beta_manager", Assert.Single(byRole.Items).UserName);
        var next = (await admin.GetFromJsonAsync<UserPage>("/api/users?role=Manager&isActive=true&pageSize=1&page=2"))!;
        Assert.Equal("gamma_multi", Assert.Single(next.Items).UserName);
        var repeated = (await admin.GetFromJsonAsync<UserPage>("/api/users?role=Manager&isActive=true&pageSize=1&page=2"))!;
        Assert.Equal(next.Items[0].Id, repeated.Items[0].Id);
        var noWildcard = (await admin.GetFromJsonAsync<UserPage>("/api/users?search=%25"))!;
        Assert.Empty(noWildcard.Items);

        using var get = await admin.GetAsync($"/api/users/{first.User.Id}");
        get.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await get.Content.ReadAsStringAsync());
        Assert.Equal(new[] { "createdAt", "displayName", "id", "isActive", "mustChangePassword", "roles", "updatedAt", "userName" },
            json.RootElement.EnumerateObject().Select(property => property.Name).Order().ToArray());
        await using var scope = database.Factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var stored = (await users.FindByIdAsync(first.User.Id.ToString()))!;
        Assert.Null(stored.Email);
        Assert.True(stored.IsActive && stored.MustChangePassword && stored.LockoutEnabled);
        Assert.True(await users.CheckPasswordAsync(stored, first.TemporaryPassword));
        Assert.NotEqual(first.TemporaryPassword, stored.PasswordHash);
        Assert.True(stored.CreatedAt.Offset == TimeSpan.Zero);
    }

    [PostgreSqlFact]
    public async Task DuplicateUserNamesAreCaseInsensitiveIncludingConcurrentCreation()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        using var admin = await AdminAsync(database);
        await CreateAsync(admin, "duplicate", "Тестовый сотрудник", AppRoles.Teacher);
        using var duplicate = await SendAsync(admin, HttpMethod.Post, "/api/users", new CreateUserRequest("DUPLICATE", "Другой сотрудник", [AppRoles.Manager]));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        var csrf = await GetCsrfAsync(admin);
        var requests = Enumerable.Range(0, 2).Select(_ => SendAsync(admin, HttpMethod.Post, "/api/users",
            new CreateUserRequest("parallel", "Параллельный сотрудник", [AppRoles.Teacher]), csrf: csrf));
        var responses = await Task.WhenAll(requests);
        try
        {
            Assert.Equal(new[] { 201, 409 }, responses.Select(response => (int)response.StatusCode).Order().ToArray());
        }
        finally { foreach (var response in responses) response.Dispose(); }
        var page = (await admin.GetFromJsonAsync<UserPage>("/api/users?search=duplicate"))!;
        Assert.Equal(1, page.TotalCount);
    }

    [PostgreSqlFact]
    public async Task UpdateUsesExplicitFieldsAndRolesAreManagedByIdentityWithImmediateSessionRevocation()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        using var admin = await AdminAsync(database);
        var target = await database.CreateUserAsync(AppRoles.Teacher);
        using var browser = database.Factory.CreateBrowser();
        (await LoginAsync(browser, target)).EnsureSuccessStatusCode();
        using var update = await SendAsync(admin, HttpMethod.Put, $"/api/users/{target.Id}", new
        {
            UserName = "renamed", DisplayName = "Новое имя", IsActive = false, MustChangePassword = true,
            PasswordHash = "must-not-be-assigned", SecurityStamp = "must-not-be-assigned", Roles = new[] { AppRoles.Admin }
        });
        update.EnsureSuccessStatusCode();
        var changed = (await update.Content.ReadFromJsonAsync<UserResponse>())!;
        Assert.Equal("renamed", changed.UserName);
        Assert.Equal("Новое имя", changed.DisplayName);
        Assert.True(changed.IsActive);
        Assert.False(changed.MustChangePassword);
        Assert.NotNull(changed.UpdatedAt);
        Assert.Equal(new[] { AppRoles.Teacher }, changed.Roles);
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync("/api/auth/me")).StatusCode);

        var renamed = target with { UserName = "renamed" };
        (await LoginAsync(browser, renamed)).EnsureSuccessStatusCode();
        using var roles = await SendAsync(admin, HttpMethod.Put, $"/api/users/{target.Id}/roles", new UpdateUserRolesRequest([AppRoles.Manager, AppRoles.Teacher]));
        roles.EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync("/api/auth/me")).StatusCode);
        (await LoginAsync(browser, renamed)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/__tests/roles/manager")).StatusCode);
        using var remove = await SendAsync(admin, HttpMethod.Put, $"/api/users/{target.Id}/roles", new UpdateUserRolesRequest([AppRoles.Teacher]));
        remove.EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync("/api/auth/me")).StatusCode);
        (await LoginAsync(browser, renamed)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Forbidden, (await browser.GetAsync("/__tests/roles/manager")).StatusCode);
        await using var scope = database.Factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var stored = (await users.FindByIdAsync(target.Id.ToString()))!;
        Assert.True(await users.CheckPasswordAsync(stored, target.Password));
        Assert.False(await users.IsInRoleAsync(stored, AppRoles.Admin));
    }

    [PostgreSqlFact]
    public async Task DisableRejectsLoginAndExistingCookieAndEnableDoesNotRestoreOldSession()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        using var admin = await AdminAsync(database);
        var target = await database.CreateUserAsync(AppRoles.Teacher);
        using var browser = database.Factory.CreateBrowser();
        using var oldCookieBrowser = database.Factory.CreateBrowser();
        (await LoginAsync(browser, target)).EnsureSuccessStatusCode();
        (await LoginAsync(oldCookieBrowser, target)).EnsureSuccessStatusCode();
        (await SendAsync(admin, HttpMethod.Post, $"/api/users/{target.Id}/disable")).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(browser, target)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(admin, HttpMethod.Post, $"/api/users/{target.Id}/disable")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(admin, HttpMethod.Post, $"/api/users/{target.Id}/reset-password")).StatusCode);
        var inactive = (await admin.GetFromJsonAsync<UserPage>("/api/users?isActive=false"))!;
        Assert.Equal(target.Id, Assert.Single(inactive.Items).Id);
        (await SendAsync(admin, HttpMethod.Post, $"/api/users/{target.Id}/enable")).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await oldCookieBrowser.GetAsync("/api/auth/me")).StatusCode);
        (await LoginAsync(browser, target)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(admin, HttpMethod.Post, $"/api/users/{target.Id}/enable")).StatusCode);
        await using var scope = database.Factory.Services.CreateAsyncScope();
        var stored = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.SingleAsync(user => user.Id == target.Id);
        Assert.True(stored.IsActive);
        Assert.Null(stored.LockoutEnd);
    }

    [PostgreSqlFact]
    public async Task ResetRevokesAllSessionsAndRequiresNewPasswordBeforeAccess()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        using var admin = await AdminAsync(database);
        var target = await database.CreateUserAsync(AppRoles.Manager);
        using var browser = database.Factory.CreateBrowser();
        using var second = database.Factory.CreateBrowser();
        (await LoginAsync(browser, target)).EnsureSuccessStatusCode();
        (await LoginAsync(second, target)).EnsureSuccessStatusCode();
        using var reset = await SendAsync(admin, HttpMethod.Post, $"/api/users/{target.Id}/reset-password");
        reset.EnsureSuccessStatusCode();
        Assert.True(reset.Headers.CacheControl?.NoStore);
        var credential = (await reset.Content.ReadFromJsonAsync<TemporaryPasswordResponse>())!;
        Assert.True(credential.User.MustChangePassword);
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await second.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(browser, target)).StatusCode);
        using var login = await LoginAsync(browser, target, credential.TemporaryPassword);
        login.EnsureSuccessStatusCode();
        Assert.True((await login.Content.ReadFromJsonAsync<CurrentUserResponse>())!.MustChangePassword);
        (await LoginAsync(second, target, credential.TemporaryPassword)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Forbidden, (await browser.GetAsync("/api/users")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/api/auth/me")).StatusCode);
        using var missingCsrf = await SendAsync(browser, HttpMethod.Post, "/api/auth/change-password",
            new ChangePasswordRequest(credential.TemporaryPassword, NewPassword()), withCsrf: false);
        Assert.Equal(HttpStatusCode.BadRequest, missingCsrf.StatusCode);
        var permanent = NewPassword();
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(browser, HttpMethod.Post, "/api/auth/change-password",
            new ChangePasswordRequest(credential.TemporaryPassword, credential.TemporaryPassword))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(browser, HttpMethod.Post, "/api/auth/change-password",
            new ChangePasswordRequest(credential.TemporaryPassword, "short"))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(browser, HttpMethod.Post, "/api/auth/change-password",
            new ChangePasswordRequest(NewPassword(), permanent))).StatusCode);
        using var change = await SendAsync(browser, HttpMethod.Post, "/api/auth/change-password", new ChangePasswordRequest(credential.TemporaryPassword, permanent));
        Assert.Equal(HttpStatusCode.NoContent, change.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await second.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(browser, target, credential.TemporaryPassword)).StatusCode);
        (await LoginAsync(browser, target, permanent)).EnsureSuccessStatusCode();
        var current = (await browser.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me"))!;
        Assert.False(current.MustChangePassword);
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(browser, HttpMethod.Post, "/api/auth/change-password", new ChangePasswordRequest(permanent, NewPassword()))).StatusCode);
        await using var scope = database.Factory.Services.CreateAsyncScope();
        var stored = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.AsNoTracking().SingleAsync(user => user.Id == target.Id);
        Assert.False(stored.MustChangePassword);
        Assert.NotNull(stored.UpdatedAt);
    }

    [PostgreSqlFact]
    public async Task NewlyCreatedAccountCannotSkipRequiredChangeAndCanLogout()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        using var admin = await AdminAsync(database);
        var credential = await CreateAsync(admin, "temporary", "Временный сотрудник", AppRoles.Teacher, AppRoles.Manager);
        using var browser = database.Factory.CreateBrowser();
        var account = new TestAccount(credential.User.Id, credential.User.UserName, credential.User.DisplayName, credential.TemporaryPassword);
        (await LoginAsync(browser, account)).EnsureSuccessStatusCode();
        var csrf = await GetCsrfAsync(browser);
        Assert.Equal(HttpStatusCode.Forbidden, (await browser.GetAsync("/api/health/ready")).StatusCode);
        (await LogoutAsync(browser, csrf)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync("/api/auth/me")).StatusCode);
    }

    [PostgreSqlFact]
    public async Task RequiredPasswordChangePreservesLockoutAndResetDoesNotClearIt()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        using var admin = await AdminAsync(database);
        var credential = await CreateAsync(admin, "lockout", "Тест блокировки", AppRoles.Teacher);
        using var browser = database.Factory.CreateBrowser();
        var account = new TestAccount(credential.User.Id, credential.User.UserName, credential.User.DisplayName, credential.TemporaryPassword);
        (await LoginAsync(browser, account)).EnsureSuccessStatusCode();
        for (var attempt = 0; attempt < 5; attempt++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(browser, HttpMethod.Post, "/api/auth/change-password",
                new ChangePasswordRequest(NewPassword(), NewPassword()))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(browser, HttpMethod.Post, "/api/auth/change-password",
            new ChangePasswordRequest(credential.TemporaryPassword, NewPassword()))).StatusCode);
        (await SendAsync(admin, HttpMethod.Post, $"/api/users/{account.Id}/reset-password")).EnsureSuccessStatusCode();
        await using var scope = database.Factory.Services.CreateAsyncScope();
        var user = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.SingleAsync(user => user.Id == account.Id);
        Assert.True(user.LockoutEnd > DateTimeOffset.UtcNow);
    }

    [PostgreSqlFact]
    public async Task EveryAdministrativeMutationRejectsMissingInvalidOrAnotherBrowsersCsrf()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        using var admin = await AdminAsync(database);
        var target = await database.CreateUserAsync(AppRoles.Teacher);
        using var other = database.Factory.CreateBrowser();
        var foreign = await GetCsrfAsync(other);
        foreach (var (method, path, body) in Operations(target.Id).Where(operation => operation.Method != HttpMethod.Get))
        {
            using var absent = await SendAsync(admin, method, path, body, withCsrf: false);
            Assert.Equal(HttpStatusCode.BadRequest, absent.StatusCode);
            using var invalid = await SendAsync(admin, method, path, body, csrf: new("invalid", "X-CSRF-TOKEN"));
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
            using var wrongBrowser = await SendAsync(admin, method, path, body, csrf: foreign);
            Assert.Equal(HttpStatusCode.BadRequest, wrongBrowser.StatusCode);
        }
        var user = (await admin.GetFromJsonAsync<UserResponse>($"/api/users/{target.Id}"))!;
        Assert.True(user.IsActive);
        Assert.False(user.MustChangePassword);
        Assert.Equal(target.UserName, user.UserName);
        Assert.Equal(new[] { AppRoles.Teacher }, user.Roles);
    }

    [PostgreSqlFact]
    public async Task AdminAndMultiRoleAdminAreProtectedFromEveryMutationIncludingSelf()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        using var admin = await AdminAsync(database);
        var multiRole = await database.CreateUserAsync(AppRoles.Admin, AppRoles.Teacher);
        var current = (await admin.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me"))!;
        foreach (var id in new[] { current.Id, multiRole.Id })
        {
            foreach (var (method, path, body) in Operations(id).Where(operation => operation.Method != HttpMethod.Get && operation.Path != "/api/users"))
            {
                using var response = await SendAsync(admin, method, path, body);
                Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            }
        }
        using var createAdmin = await SendAsync(admin, HttpMethod.Post, "/api/users", new CreateUserRequest("illegaladmin", "Повышение прав", [AppRoles.Admin]));
        Assert.Equal(HttpStatusCode.BadRequest, createAdmin.StatusCode);
        var teacher = await database.CreateUserAsync(AppRoles.Teacher);
        using var elevate = await SendAsync(admin, HttpMethod.Put, $"/api/users/{teacher.Id}/roles", new UpdateUserRolesRequest([AppRoles.Admin, AppRoles.Teacher]));
        Assert.Equal(HttpStatusCode.BadRequest, elevate.StatusCode);
        using var verify = database.Factory.CreateBrowser();
        (await LoginAsync(verify, multiRole)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/auth/me")).StatusCode);
    }

    [PostgreSqlFact]
    public async Task ValidationAndMissingResourcesReturnSafeProblems()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        using var admin = await AdminAsync(database);
        foreach (var query in new[] { "page=0", "page=1000001", "pageSize=0", "pageSize=101", "page=abc", "role=Student", "isActive=invalid", "search=" + new string('x', 257) })
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync("/api/users?" + query)).StatusCode);
        foreach (var id in new[] { "invalid", Guid.Empty.ToString() })
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync("/api/users/" + id)).StatusCode);
        foreach (var request in new[]
        {
            new CreateUserRequest(null, null, null), new CreateUserRequest("has space", "Имя", [AppRoles.Teacher]),
            new CreateUserRequest("valid", new string('x', 201), [AppRoles.Teacher]),
            new CreateUserRequest("valid", "name\n", [AppRoles.Teacher]), new CreateUserRequest("valid", "Имя", []),
            new CreateUserRequest("valid", "Имя", [AppRoles.Teacher, AppRoles.Teacher]),
            new CreateUserRequest("valid", "Имя", ["Student"])
        })
        {
            using var response = await SendAsync(admin, HttpMethod.Post, "/api/users", request);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        }
        foreach (var (method, path, body) in Operations(Guid.NewGuid()).Where(operation => operation.Path != "/api/users"))
            Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(admin, method, path, body)).StatusCode);
    }

    [PostgreSqlFact]
    public async Task MigrationPreservesExistingAdminPasswordStampRolesAndSupportsRepeatApplication()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var admin = await database.CreateUserAsync(AppRoles.Admin);
        await using var scope = database.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var before = await db.Users.AsNoTracking().SingleAsync(user => user.Id == admin.Id);
        var migrator = db.GetService<IMigrator>();
        // Only this test's random database is downgraded to simulate the pre-existing schema.
        await migrator.MigrateAsync("20261020152335_InitialIdentity");
        var started = DateTimeOffset.UtcNow.AddSeconds(-1);
        await db.Database.MigrateAsync();
        await db.Database.MigrateAsync();
        var after = await db.Users.AsNoTracking().SingleAsync(user => user.Id == admin.Id);
        Assert.Equal(before.PasswordHash, after.PasswordHash);
        Assert.Equal(before.SecurityStamp, after.SecurityStamp);
        Assert.Equal(before.UserName, after.UserName);
        Assert.Equal(before.DisplayName, after.DisplayName);
        Assert.True(after.IsActive);
        Assert.False(after.MustChangePassword);
        Assert.Null(after.UpdatedAt);
        Assert.True(after.CreatedAt >= started);
        Assert.False(db.Database.HasPendingModelChanges());
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.True(await users.IsInRoleAsync(after, AppRoles.Admin));
        Assert.True(await users.CheckPasswordAsync(after, admin.Password));
        Assert.Equal(11, (await db.Database.GetAppliedMigrationsAsync()).Count());
    }

    private static string NewPassword() => "Test-only-" + Guid.NewGuid().ToString("N") + "!9aA";

    private static async Task<HttpClient> AdminAsync(AuthenticationTestDatabase database)
    {
        var client = database.Factory.CreateBrowser();
        (await LoginAsync(client, await database.CreateUserAsync(AppRoles.Admin))).EnsureSuccessStatusCode();
        return client;
    }

    private static async Task<TemporaryPasswordResponse> CreateAsync(HttpClient admin, string name, string displayName, params string[] roles)
    {
        using var response = await SendAsync(admin, HttpMethod.Post, "/api/users", new CreateUserRequest(name, displayName, roles));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var result = (await response.Content.ReadFromJsonAsync<TemporaryPasswordResponse>())!;
        Assert.Equal($"/api/users/{result.User.Id}", response.Headers.Location?.ToString());
        Assert.True(result.TemporaryPassword.Length >= 32);
        return result;
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path,
        object? body = null, bool withCsrf = true, TestCsrfToken? csrf = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null) request.Content = JsonContent.Create(body);
        if (withCsrf && method != HttpMethod.Get)
        {
            csrf ??= await GetCsrfAsync(client);
            request.Headers.Add(csrf.HeaderName, csrf.RequestToken);
        }
        return await client.SendAsync(request);
    }

    private static IEnumerable<(HttpMethod Method, string Path, object? Body)> Operations(Guid id)
    {
        yield return (HttpMethod.Get, "/api/users", null);
        yield return (HttpMethod.Get, $"/api/users/{id}", null);
        yield return (HttpMethod.Post, "/api/users", new CreateUserRequest("newuser", "Новый сотрудник", [AppRoles.Teacher]));
        yield return (HttpMethod.Put, $"/api/users/{id}", new UpdateUserRequest("updated", "Изменённый сотрудник"));
        yield return (HttpMethod.Put, $"/api/users/{id}/roles", new UpdateUserRolesRequest([AppRoles.Manager]));
        yield return (HttpMethod.Post, $"/api/users/{id}/disable", null);
        yield return (HttpMethod.Post, $"/api/users/{id}/enable", null);
        yield return (HttpMethod.Post, $"/api/users/{id}/reset-password", null);
    }
}
