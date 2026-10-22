using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SchoolCRM.Application.Authentication;
using SchoolCRM.Application.Classrooms;
using SchoolCRM.Infrastructure.Persistence;
using Xunit;
using static SchoolCRM.IntegrationTests.AuthenticationTestClient;

namespace SchoolCRM.IntegrationTests;

public sealed class ClassroomEndpointTests
{
    [PostgreSqlTheory]
    [InlineData(null, 401, 401)]
    [InlineData("Teacher", 200, 403)]
    [InlineData("Manager", 200, 403)]
    [InlineData("Teacher,Manager", 200, 403)]
    [InlineData("Admin", 200, 201)]
    [InlineData("Admin,Teacher", 200, 201)]
    public async Task AccessMatrixEnforcedOnEveryEndpoint(string? roles, int read, int create)
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        using var admin = await AdminAsync(database);
        var existing = await CreateAsync(admin, "101");
        using var client = database.Factory.CreateBrowser();
        if (roles is not null) (await LoginAsync(client, await database.CreateUserAsync(roles.Split(',')))).EnsureSuccessStatusCode();
        foreach (var path in new[] { "/api/classrooms", $"/api/classrooms/{existing.Id}" })
        {
            using var response = await client.GetAsync(path);
            Assert.Equal(read, (int)response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
        }
        using var post = await SendAsync(client, HttpMethod.Post, "/api/classrooms", Input("102"));
        Assert.Equal(create, (int)post.StatusCode);
        using var put = await SendAsync(client, HttpMethod.Put, $"/api/classrooms/{existing.Id}", Input("103"));
        Assert.Equal(create == 201 ? 200 : create, (int)put.StatusCode);
        var stored = (await admin.GetFromJsonAsync<ClassroomResponse>($"/api/classrooms/{existing.Id}"))!;
        Assert.Equal(create == 201 ? "103" : "101", stored.Number);
    }

    [PostgreSqlFact]
    public async Task CreateUpdateReadSearchAndPageUseRealPostgresAndExplicitContracts()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        using var admin = await AdminAsync(database);
        var first = await CreateAsync(admin, " 0101 ", " Информатика ", -1, " <b>Обычный текст</b>\nСтрока ");
        Assert.Equal("0101", first.Number);
        Assert.Equal("Информатика", first.Name);
        Assert.Equal(-1, first.Floor);
        Assert.Equal("<b>Обычный текст</b>\nСтрока", first.Description);
        Assert.Equal(DateTimeKind.Utc, first.CreatedAt.Kind);
        Assert.Null(first.UpdatedAt);
        await CreateAsync(admin, "101");
        await CreateAsync(admin, "301А");
        await CreateAsync(admin, "ЛАБ%_\\1");
        foreach (var search in new[] { "инФОРМАТИКА", "0101", "301а", "%", "_", "\\" })
        {
            var result = (await admin.GetFromJsonAsync<ClassroomPage>("/api/classrooms?search=" + Uri.EscapeDataString(search)))!;
            Assert.Equal(1, result.TotalCount);
            Assert.Single(result.Items);
        }
        var page = (await admin.GetFromJsonAsync<ClassroomPage>("/api/classrooms?pageSize=1"))!;
        Assert.Equal(4, page.TotalCount);
        Assert.Equal(first.Id, Assert.Single(page.Items).Id);
        var next = (await admin.GetFromJsonAsync<ClassroomPage>("/api/classrooms?pageSize=1&page=2"))!;
        Assert.Equal("101", Assert.Single(next.Items).Number);
        Assert.Equal(next.Items[0].Id, (await admin.GetFromJsonAsync<ClassroomPage>("/api/classrooms?pageSize=1&page=2"))!.Items[0].Id);
        Assert.Empty((await admin.GetFromJsonAsync<ClassroomPage>("/api/classrooms?search=missing"))!.Items);

        using var update = await SendAsync(admin, HttpMethod.Put, $"/api/classrooms/{first.Id}", new
        {
            Number = "0101", Name = " Новое название ", Floor = 0, Description = " ",
            Id = Guid.NewGuid(), CreatedAt = DateTime.UnixEpoch, UpdatedAt = DateTime.UnixEpoch
        });
        update.EnsureSuccessStatusCode();
        var changed = (await update.Content.ReadFromJsonAsync<ClassroomResponse>())!;
        Assert.Equal(first.Id, changed.Id);
        Assert.Equal(first.CreatedAt, changed.CreatedAt);
        Assert.Equal("Новое название", changed.Name);
        Assert.Equal(0, changed.Floor);
        Assert.Null(changed.Description);
        Assert.NotNull(changed.UpdatedAt);
        using var noOp = await SendAsync(admin, HttpMethod.Put, $"/api/classrooms/{first.Id}", Input(changed.Number, changed.Name, changed.Floor));
        Assert.Equal(changed.UpdatedAt, (await noOp.Content.ReadFromJsonAsync<ClassroomResponse>())!.UpdatedAt);
        using var get = await admin.GetAsync($"/api/classrooms/{first.Id}");
        using var json = JsonDocument.Parse(await get.Content.ReadAsStringAsync());
        Assert.Equal(new[] { "createdAt", "description", "floor", "id", "name", "number", "updatedAt" },
            json.RootElement.EnumerateObject().Select(property => property.Name).Order().ToArray());
    }

    [PostgreSqlFact]
    public async Task NumberUniquenessCoversTrimCaseUpdateAndConcurrentRequests()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        using var admin = await AdminAsync(database);
        var original = await CreateAsync(admin, "101А");
        foreach (var number in new[] { "101А", "101а", " 101а " })
            Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(admin, HttpMethod.Post, "/api/classrooms", Input(number))).StatusCode);
        await CreateAsync(admin, "101");
        var leadingZero = await CreateAsync(admin, "0101");
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(admin, HttpMethod.Put, $"/api/classrooms/{leadingZero.Id}", Input("101а"))).StatusCode);
        Assert.Equal("0101", (await admin.GetFromJsonAsync<ClassroomResponse>($"/api/classrooms/{leadingZero.Id}"))!.Number);
        var csrf = await GetCsrfAsync(admin);
        var responses = await Task.WhenAll(new[] { " ПАР-1 ", "пар-1" }.Select(number =>
            SendAsync(admin, HttpMethod.Post, "/api/classrooms", Input(number), csrf)));
        try { Assert.Equal(new[] { 201, 409 }, responses.Select(response => (int)response.StatusCode).Order().ToArray()); }
        finally { foreach (var response in responses) response.Dispose(); }
        Assert.Equal(1, (await admin.GetFromJsonAsync<ClassroomPage>("/api/classrooms?search=" + Uri.EscapeDataString("пар-1")))!.TotalCount);
        Assert.Equal(original.Id, (await admin.GetFromJsonAsync<ClassroomPage>("/api/classrooms?search=" + Uri.EscapeDataString("101а")))!.Items.Single().Id);
    }

    [PostgreSqlFact]
    public async Task CsrfAndRequiredPasswordChangeProtectEveryMutation()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        using var admin = await AdminAsync(database);
        var existing = await CreateAsync(admin, "101");
        using var other = await AdminAsync(database);
        var foreign = await GetCsrfAsync(other);
        foreach (var csrf in new TestCsrfToken?[] { null, new("invalid", "X-CSRF-TOKEN"), foreign })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(admin, HttpMethod.Post, "/api/classrooms", Input("102"), csrf, freshCsrf: false)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(admin, HttpMethod.Put, $"/api/classrooms/{existing.Id}", Input("103"), csrf, freshCsrf: false)).StatusCode);
        }
        Assert.Equal(1, (await admin.GetFromJsonAsync<ClassroomPage>("/api/classrooms"))!.TotalCount);
        var current = (await admin.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me"))!;
        await using (var scope = database.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = await db.Users.SingleAsync(user => user.Id == current.Id);
            user.MustChangePassword = true;
            await db.SaveChangesAsync();
        }
        foreach (var (method, path) in new[] { (HttpMethod.Get, "/api/classrooms"), (HttpMethod.Get, $"/api/classrooms/{existing.Id}"),
            (HttpMethod.Post, "/api/classrooms"), (HttpMethod.Put, $"/api/classrooms/{existing.Id}") })
        {
            using var response = await SendAsync(admin, method, path, method == HttpMethod.Get ? null : Input("102"));
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Contains("password_change_required", await response.Content.ReadAsStringAsync());
        }
        (await LogoutAsync(admin)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await admin.GetAsync("/api/classrooms")).StatusCode);
    }

    [PostgreSqlFact]
    public async Task ValidationMalformedPayloadsMissingResourcesAndUnsupportedDeleteAreSafe()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        using var admin = await AdminAsync(database);
        foreach (var query in new[] { "page=0", "page=1000001", "pageSize=0", "pageSize=101", "page=abc", "search=" + new string('x', 257) })
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync("/api/classrooms?" + query)).StatusCode);
        foreach (var id in new[] { "invalid", Guid.Empty.ToString() })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync("/api/classrooms/" + id)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(admin, HttpMethod.Put, "/api/classrooms/" + id, Input("101"))).StatusCode);
        }
        foreach (var body in new[] { Input(null), Input(" "), Input(new string('x', 33)), Input("101", new string('x', 201)), Input("101", description: new string('x', 2001)) })
        {
            using var response = await SendAsync(admin, HttpMethod.Post, "/api/classrooms", body);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        }
        var csrf = await GetCsrfAsync(admin);
        foreach (var payload in new[] { "{", "{\"number\":\"101\",\"floor\":1.5}", "{\"number\":\"101\",\"floor\":2147483648}" })
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, "/api/classrooms") { Content = new StringContent(payload, Encoding.UTF8, "application/json") };
            message.Headers.Add(csrf.HeaderName, csrf.RequestToken);
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.SendAsync(message)).StatusCode);
        }
        var missing = "/api/classrooms/" + Guid.NewGuid();
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(missing)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(admin, HttpMethod.Put, missing, Input("101"))).StatusCode);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await admin.DeleteAsync(missing)).StatusCode);
    }

    [PostgreSqlFact]
    public async Task MigrationPreservesAllIdentityDataAndDatabaseEnforcesConstraints()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var admin = await database.CreateUserAsync(AppRoles.Admin, AppRoles.Teacher);
        await database.CreateUserAsync(AppRoles.Manager);
        await using var scope = database.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.GetService<IMigrator>().MigrateAsync("20261021052133_UserManagement");
        var before = JsonSerializer.Serialize(await db.Users.AsNoTracking().OrderBy(user => user.Id).ToListAsync());
        var roles = JsonSerializer.Serialize(await db.Roles.AsNoTracking().OrderBy(role => role.Id).ToListAsync());
        var links = JsonSerializer.Serialize(await db.UserRoles.AsNoTracking().OrderBy(link => link.UserId).ThenBy(link => link.RoleId).ToListAsync());
        await db.Database.MigrateAsync();
        await db.Database.MigrateAsync();
        Assert.Equal(before, JsonSerializer.Serialize(await db.Users.AsNoTracking().OrderBy(user => user.Id).ToListAsync()));
        Assert.Equal(roles, JsonSerializer.Serialize(await db.Roles.AsNoTracking().OrderBy(role => role.Id).ToListAsync()));
        Assert.Equal(links, JsonSerializer.Serialize(await db.UserRoles.AsNoTracking().OrderBy(link => link.UserId).ThenBy(link => link.RoleId).ToListAsync()));
        Assert.False(db.Database.HasPendingModelChanges());
        using var client = database.Factory.CreateBrowser();
        (await LoginAsync(client, admin)).EnsureSuccessStatusCode();
        await CreateAsync(client, "101А");
        // Direct SQL bypasses the application and proves that PostgreSQL guarantees the invariant.
        var duplicate = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO \"Classrooms\" (\"Id\", \"Number\", \"CreatedAt\") VALUES ({Guid.NewGuid()}, {" 101а "}, {DateTime.UtcNow})"));
        Assert.Equal(PostgresErrorCodes.UniqueViolation, duplicate.SqlState);
        var blank = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO \"Classrooms\" (\"Id\", \"Number\", \"CreatedAt\") VALUES ({Guid.NewGuid()}, {"   "}, {DateTime.UtcNow})"));
        Assert.Equal(PostgresErrorCodes.CheckViolation, blank.SqlState);
        // A different unique violation must remain an internal error, never a duplicate-number 409.
        await db.Database.ExecuteSqlRawAsync("CREATE UNIQUE INDEX \"Test_NameUnique\" ON \"Classrooms\" (\"Name\")");
        await CreateAsync(client, "102", "Имя");
        using var unrelated = await SendAsync(client, HttpMethod.Post, "/api/classrooms", Input("103", "Имя"));
        Assert.Equal(HttpStatusCode.InternalServerError, unrelated.StatusCode);
        Assert.DoesNotContain("Test_NameUnique", await unrelated.Content.ReadAsStringAsync());
    }

    [PostgreSqlFact]
    public async Task ProductionHttpsEnforcementIncludesClassroomsAndDoesNotTrustForwardedHeader()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        await using var factory = new AuthenticationTestFactory(database.ConnectionString, "Production");
        using var client = factory.CreateBrowser();
        client.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/classrooms")).StatusCode);
        using var https = factory.CreateBrowser(https: true);
        Assert.Equal(HttpStatusCode.Unauthorized, (await https.GetAsync("/api/classrooms")).StatusCode);
    }

    private static CreateClassroomRequest Input(string? number, string? name = null, int? floor = null, string? description = null)
        => new(number, name, floor, description);

    private static async Task<HttpClient> AdminAsync(AuthenticationTestDatabase database)
    {
        var client = database.Factory.CreateBrowser();
        (await LoginAsync(client, await database.CreateUserAsync(AppRoles.Admin))).EnsureSuccessStatusCode();
        return client;
    }

    private static async Task<ClassroomResponse> CreateAsync(HttpClient client, string number, string? name = null,
        int? floor = null, string? description = null)
    {
        using var response = await SendAsync(client, HttpMethod.Post, "/api/classrooms", Input(number, name, floor, description));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var classroom = (await response.Content.ReadFromJsonAsync<ClassroomResponse>())!;
        Assert.Equal($"/api/classrooms/{classroom.Id}", response.Headers.Location?.ToString());
        return classroom;
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path,
        object? body = null, TestCsrfToken? csrf = null, bool freshCsrf = true)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null) request.Content = JsonContent.Create(body);
        if (method != HttpMethod.Get && freshCsrf) csrf ??= await GetCsrfAsync(client);
        if (csrf is not null) request.Headers.Add(csrf.HeaderName, csrf.RequestToken);
        return await client.SendAsync(request);
    }
}
