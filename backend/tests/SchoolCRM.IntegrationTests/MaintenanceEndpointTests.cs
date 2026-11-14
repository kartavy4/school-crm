using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SchoolCRM.Application.Authentication;
using SchoolCRM.Application.Classrooms;
using SchoolCRM.Application.Equipment;
using SchoolCRM.Domain.Equipment;
using SchoolCRM.Infrastructure.Equipment;
using SchoolCRM.Infrastructure.Identity;
using SchoolCRM.Infrastructure.Persistence;
using SchoolCRM.Infrastructure.Persistence.Configurations;
using Xunit;
using static SchoolCRM.IntegrationTests.AuthenticationTestClient;

namespace SchoolCRM.IntegrationTests;

public sealed class MaintenanceEndpointTests
{
    private static readonly CreateMaintenanceRecordRequest Input = new(new(2026, 10, 22), "  Замена картриджа\nТестовая печать  ");
    private static string Path(Guid id) => $"/api/equipment/{id}/maintenance";

    [PostgreSqlTheory]
    [InlineData(null, 401, 401)] [InlineData("Teacher", 200, 403)] [InlineData("Manager", 200, 403)]
    [InlineData("Teacher,Manager", 200, 403)] [InlineData("Admin", 200, 201)] [InlineData("Admin,Teacher", 200, 201)]
    public async Task AccessMatrixAndAppendOnlyRoutes(string? roles, int read, int write)
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); using var admin = await AdminAsync(database);
        var equipment = await EquipmentAsync(admin);
        using var client = database.Factory.CreateBrowser();
        if (roles is not null) (await LoginAsync(client, await database.CreateUserAsync(roles.Split(',')))).EnsureSuccessStatusCode();
        using var get = await client.GetAsync(Path(equipment.Id));
        Assert.Equal(read, (int)get.StatusCode); Assert.True(get.Headers.CacheControl?.NoStore);
        using var post = await PostAsync(client, equipment.Id, Input);
        Assert.Equal(write, (int)post.StatusCode); Assert.True(post.Headers.CacheControl?.NoStore);
        if (write == 201)
        {
            Assert.Null(post.Headers.Location);
            var record = (await post.Content.ReadFromJsonAsync<MaintenanceRecordResponse>())!;
            foreach (var method in new[] { HttpMethod.Put, HttpMethod.Patch, HttpMethod.Delete })
            {
                Assert.Equal(HttpStatusCode.MethodNotAllowed, (await SendAsync(client, method, Path(equipment.Id), Input)).StatusCode);
                Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(client, method, Path(equipment.Id) + "/" + record.Id, Input)).StatusCode);
            }
        }
    }

    [PostgreSqlFact]
    public async Task CreateUsesRouteAndSessionAndDoesNotChangeEquipmentOrExposeIdentitySecrets()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); using var admin = await AdminAsync(database);
        var equipment = await EquipmentAsync(admin); var other = await EquipmentAsync(admin);
        var me = (await admin.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me"))!;
        var before = DateTime.UtcNow.AddSeconds(-1);
        using var response = await PostAsync(admin, equipment.Id, new { Input.PerformedOn, Input.Description,
            EquipmentId = other.Id, CreatedByUserId = Guid.NewGuid(), CreatedAt = DateTime.UnixEpoch, Id = Guid.NewGuid(), EquipmentStatus = "Retired" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var json = await response.Content.ReadAsStringAsync();
        foreach (var field in new[] { "passwordHash", "securityStamp", "concurrencyStamp", "email", "createdByUserId" }) Assert.DoesNotContain(field, json);
        Assert.Contains("\"performedOn\":\"2026-10-22\"", json);
        var record = (await response.Content.ReadFromJsonAsync<MaintenanceRecordResponse>())!;
        Assert.Equal(equipment.Id, record.EquipmentId); Assert.Equal(Input.PerformedOn, record.PerformedOn);
        Assert.Equal(Input.Description!.Trim(), record.Description); Assert.Equal(me.DisplayName, record.CreatedByDisplayName);
        Assert.Equal(DateTimeKind.Utc, record.CreatedAt.Kind); Assert.InRange(record.CreatedAt, before, DateTime.UtcNow);
        Assert.Equal(record, Assert.Single((await PageAsync(admin, equipment.Id)).Items));
        Assert.Empty((await PageAsync(admin, other.Id)).Items);
        await using var scope = database.Factory.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var saved = await db.EquipmentMaintenanceRecords.AsNoTracking().SingleAsync();
        Assert.Equal(me.Id, saved.CreatedByUserId); Assert.Equal(record.CreatedAt, saved.CreatedAt);
        Assert.Equal(equipment, await admin.GetFromJsonAsync<EquipmentResponse>($"/api/equipment/{equipment.Id}"));
    }

    [PostgreSqlFact]
    public async Task ValidationAndMissingEquipmentReturnSafeErrors()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); using var admin = await AdminAsync(database);
        var equipment = await EquipmentAsync(admin);
        foreach (var query in new[] { "page=0", "page=1000001", "pageSize=0", "pageSize=101", "page=abc" })
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync(Path(equipment.Id) + "?" + query)).StatusCode);
        foreach (var id in new[] { "bad", Guid.Empty.ToString() })
            foreach (var method in new[] { HttpMethod.Get, HttpMethod.Post })
                Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(admin, method, $"/api/equipment/{id}/maintenance", method == HttpMethod.Post ? Input : null)).StatusCode);
        var missing = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(Path(missing))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(admin, missing, Input)).StatusCode);
        foreach (var input in new[] { Input with { Description = null }, Input with { Description = " \n\t " },
            Input with { Description = new string('x', 2001) }, Input with { Description = "bad\0" },
            Input with { Description = "bad\u0001" }, Input with { PerformedOn = null }, Input with { PerformedOn = default(DateOnly) } })
        {
            using var response = await PostAsync(admin, equipment.Id, input);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        }
        var csrf = await GetCsrfAsync(admin);
        foreach (var body in new[] { "{", "{}", "{\"performedOn\":\"2026-02-30\",\"description\":\"a\"}",
            "{\"performedOn\":\"2026-10-22T00:00:00Z\",\"description\":\"a\"}" })
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, Path(equipment.Id)) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
            request.Headers.Add(csrf.HeaderName, csrf.RequestToken);
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.SendAsync(request)).StatusCode);
        }
        Assert.Empty((await PageAsync(admin, equipment.Id)).Items);
    }

    [PostgreSqlFact]
    public async Task PaginationUsesAllThreeDescendingKeysAndBoundedSqlProjection()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); using var admin = await AdminAsync(database);
        var equipment = await EquipmentAsync(admin); var other = await EquipmentAsync(admin);
        for (var i = 0; i < 5; i++) (await PostAsync(admin, equipment.Id, Input with { PerformedOn = new DateOnly(2026, 10, 20 + i % 2) })).EnsureSuccessStatusCode();
        (await PostAsync(admin, other.Id, Input)).EnsureSuccessStatusCode();
        await using var scope = database.Factory.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE \"EquipmentMaintenanceRecords\" SET \"CreatedAt\" = {DateTime.UnixEpoch}");
        var newest = await db.EquipmentMaintenanceRecords.Where(r => r.EquipmentId == equipment.Id && r.PerformedOn == new DateOnly(2026, 10, 21)).FirstAsync();
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE \"EquipmentMaintenanceRecords\" SET \"CreatedAt\" = {DateTime.UnixEpoch.AddDays(1)} WHERE \"Id\" = {newest.Id}");
        var expected = await db.EquipmentMaintenanceRecords.AsNoTracking().Where(r => r.EquipmentId == equipment.Id)
            .OrderByDescending(r => r.PerformedOn).ThenByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id).Select(r => r.Id).ToListAsync();
        var actual = new List<Guid>();
        for (var page = 1; page <= 3; page++)
        {
            var value = await PageAsync(admin, equipment.Id, page, 2);
            Assert.Equal(5, value.TotalCount); Assert.Equal(page, value.Page); Assert.Equal(2, value.PageSize);
            actual.AddRange(value.Items.Select(r => r.Id));
        }
        Assert.Equal(expected, actual); Assert.Equal(newest.Id, actual[0]);
        Assert.Empty((await PageAsync(admin, equipment.Id, 1000000, 100)).Items);
        var capture = new CaptureCommands();
        await using var measured = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(database.ConnectionString).AddInterceptors(capture).Options);
        var result = await new MaintenanceService(measured).ListAsync(equipment.Id, new(1, 2), CancellationToken.None);
        Assert.Equal(2, result!.Items.Count); Assert.Equal(3, capture.Commands.Count);
        var sql = capture.Commands[^1];
        Assert.Contains("JOIN \"AspNetUsers\"", sql); Assert.Contains("LIMIT", sql); Assert.Contains("OFFSET", sql); Assert.Contains("ORDER BY", sql);
        Assert.DoesNotContain("PasswordHash", sql); Assert.Empty(measured.ChangeTracker.Entries());
    }

    [PostgreSqlFact]
    public async Task HistoryBlocksDeleteAndSurvivesRetirementRelocationAuthorRenameAndDisable()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var author = await database.CreateUserAsync(AppRoles.Admin);
        using var authorClient = database.Factory.CreateBrowser(); (await LoginAsync(authorClient, author)).EnsureSuccessStatusCode();
        var equipment = await EquipmentAsync(authorClient); var empty = await EquipmentAsync(authorClient);
        for (var i = 0; i < 2; i++) (await PostAsync(authorClient, equipment.Id, Input)).EnsureSuccessStatusCode();
        var original = (await PageAsync(authorClient, equipment.Id)).Items;
        using var delete = await SendAsync(authorClient, HttpMethod.Delete, $"/api/equipment/{equipment.Id}");
        Assert.Equal(HttpStatusCode.Conflict, delete.StatusCode); Assert.Contains("equipment_maintenance_exists", await delete.Content.ReadAsStringAsync());
        Assert.Equal(equipment, await authorClient.GetFromJsonAsync<EquipmentResponse>($"/api/equipment/{equipment.Id}"));
        Assert.Equal(original, (await PageAsync(authorClient, equipment.Id)).Items);
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(authorClient, HttpMethod.Delete, $"/api/equipment/{empty.Id}")).StatusCode);
        using var roomPost = await SendAsync(authorClient, HttpMethod.Post, "/api/classrooms", new CreateClassroomRequest("999", null, null, null));
        var room = (await roomPost.Content.ReadFromJsonAsync<ClassroomResponse>())!;
        using var update = await SendAsync(authorClient, HttpMethod.Put, $"/api/equipment/{equipment.Id}", new { Name = "Списанный принтер", Type = "Printer", Status = "Retired", ClassroomId = room.Id });
        update.EnsureSuccessStatusCode(); Assert.Equal(original, (await PageAsync(authorClient, equipment.Id)).Items);
        // Existing Users API protects Admins. Remove Admin in this isolated fixture before testing its supported rename/disable workflow.
        await using (var scope = database.Factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(); var user = (await users.FindByIdAsync(author.Id.ToString()))!;
            Assert.True((await users.RemoveFromRoleAsync(user, AppRoles.Admin)).Succeeded);
            Assert.True((await users.AddToRoleAsync(user, AppRoles.Teacher)).Succeeded);
        }
        using var admin = await AdminAsync(database);
        using var rename = await SendAsync(admin, HttpMethod.Put, $"/api/users/{author.Id}", new { author.UserName, DisplayName = "Новое имя автора" });
        rename.EnsureSuccessStatusCode();
        (await SendAsync(admin, HttpMethod.Post, $"/api/users/{author.Id}/disable")).EnsureSuccessStatusCode();
        var history = (await PageAsync(admin, equipment.Id)).Items;
        Assert.Equal(original.Select(r => r.Id), history.Select(r => r.Id));
        Assert.All(history, r => Assert.Equal("Новое имя автора", r.CreatedByDisplayName));
        Assert.Equal(original.Select(r => r.CreatedAt), history.Select(r => r.CreatedAt));
    }

    [PostgreSqlFact]
    public async Task MigrationPreservesOldTablesAndEnforcesTypesConstraintsIndexesAndRestrictFks()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); using var admin = await AdminAsync(database);
        var equipment = await EquipmentAsync(admin);
        (await SendAsync(admin, HttpMethod.Post, "/api/classrooms", new CreateClassroomRequest("099", "Тест", 1, "Текст"))).EnsureSuccessStatusCode();
        await using var scope = database.Factory.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.GetService<IMigrator>().MigrateAsync("20261022095243_Equipment");
        var before = await SnapshotAsync(database.ConnectionString);
        await db.Database.MigrateAsync(); await db.Database.MigrateAsync();
        Assert.True(before.SequenceEqual(await SnapshotAsync(database.ConnectionString)), "All previous data must be preserved.");
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.Equal(11, (await db.Database.GetAppliedMigrationsAsync()).Count());
        (await PostAsync(admin, equipment.Id, Input)).EnsureSuccessStatusCode();
        var record = await db.EquipmentMaintenanceRecords.AsNoTracking().SingleAsync();
        Assert.Equal(new DateOnly(2026, 10, 22), record.PerformedOn); Assert.Equal(DateTimeKind.Utc, record.CreatedAt.Kind);
        foreach (var (value, state) in new[] { (" \t\n ", PostgresErrorCodes.CheckViolation),
            (new string('x', 2001), PostgresErrorCodes.StringDataRightTruncation) })
        {
            var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync("UPDATE \"EquipmentMaintenanceRecords\" SET \"Description\" = {0}", value));
            Assert.Equal(state, error.SqlState);
        }
        foreach (var field in new[] { "EquipmentId", "CreatedByUserId" })
        {
            // SQL identifiers come only from these fixed test allowlists; values remain parameters.
            var sql = $"UPDATE \"EquipmentMaintenanceRecords\" SET \"{field}\" = {{0}}";
            var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(sql, Guid.NewGuid()));
            Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, error.SqlState);
        }
        foreach (var field in new[] { "EquipmentId", "PerformedOn", "Description", "CreatedByUserId", "CreatedAt" })
        {
            var sql = $"UPDATE \"EquipmentMaintenanceRecords\" SET \"{field}\" = NULL";
            var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(sql));
            Assert.Equal(PostgresErrorCodes.NotNullViolation, error.SqlState);
        }
        foreach (var (table, id) in new[] { ("Equipment", equipment.Id), ("AspNetUsers", record.CreatedByUserId) })
        {
            var sql = $"DELETE FROM \"{table}\" WHERE \"Id\" = {{0}}";
            var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(sql, id));
            Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, error.SqlState);
        }
        await using var connection = new NpgsqlConnection(database.ConnectionString); await connection.OpenAsync();
        await using var columns = new NpgsqlCommand("SELECT column_name || ':' || data_type FROM information_schema.columns WHERE table_name = 'EquipmentMaintenanceRecords'", connection);
        var types = new List<string>(); await using (var reader = await columns.ExecuteReaderAsync()) while (await reader.ReadAsync()) types.Add(reader.GetString(0));
        Assert.Contains("PerformedOn:date", types); Assert.Contains("CreatedAt:timestamp with time zone", types);
        await using var indexes = new NpgsqlCommand("SELECT indexdef FROM pg_indexes WHERE tablename = 'EquipmentMaintenanceRecords'", connection);
        var definitions = new List<string>(); await using (var reader = await indexes.ExecuteReaderAsync()) while (await reader.ReadAsync()) definitions.Add(reader.GetString(0));
        Assert.Contains(definitions, sql => sql.Contains("\"EquipmentId\", \"PerformedOn\" DESC, \"CreatedAt\" DESC, \"Id\" DESC"));
        Assert.True(before.SequenceEqual(await SnapshotAsync(database.ConnectionString)));
    }

    [PostgreSqlFact]
    public async Task CsrfAndRequiredPasswordChangeProtectMaintenance()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); using var admin = await AdminAsync(database);
        var equipment = await EquipmentAsync(admin); using var other = await AdminAsync(database); using var anonymous = database.Factory.CreateBrowser();
        foreach (var csrf in new TestCsrfToken?[] { null, new("invalid", "X-CSRF-TOKEN"), await GetCsrfAsync(other), await GetCsrfAsync(anonymous) })
            Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(admin, HttpMethod.Post, Path(equipment.Id), Input, csrf, false)).StatusCode);
        Assert.Empty((await PageAsync(admin, equipment.Id)).Items);
        (await PostAsync(admin, equipment.Id, Input)).EnsureSuccessStatusCode();
        var me = (await admin.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me"))!;
        await using (var scope = database.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>(); var user = await db.Users.SingleAsync(u => u.Id == me.Id);
            user.MustChangePassword = true; await db.SaveChangesAsync();
        }
        foreach (var method in new[] { HttpMethod.Get, HttpMethod.Post })
        {
            using var response = await SendAsync(admin, method, Path(equipment.Id), method == HttpMethod.Post ? Input : null);
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode); Assert.Contains("password_change_required", await response.Content.ReadAsStringAsync());
        }
        (await LogoutAsync(admin)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await admin.GetAsync(Path(equipment.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await PostAsync(admin, equipment.Id, Input)).StatusCode);
    }

    [PostgreSqlTheory]
    [InlineData(true)] [InlineData(false)]
    public async Task DisabledAndRevokedSessionsCannotReadOrCreate(bool disabled)
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); var account = await database.CreateUserAsync(AppRoles.Admin);
        using var client = database.Factory.CreateBrowser(); (await LoginAsync(client, account)).EnsureSuccessStatusCode();
        var equipment = await EquipmentAsync(client); var csrf = await GetCsrfAsync(client);
        await using (var scope = database.Factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(); var user = (await users.FindByIdAsync(account.Id.ToString()))!;
            if (disabled) { user.IsActive = false; Assert.True((await users.UpdateAsync(user)).Succeeded); }
            else Assert.True((await users.UpdateSecurityStampAsync(user)).Succeeded);
        }
        foreach (var method in new[] { HttpMethod.Get, HttpMethod.Post })
            Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(client, method, Path(equipment.Id), method == HttpMethod.Post ? Input : null, csrf, false)).StatusCode);
    }

    [PostgreSqlFact]
    public async Task ConcurrentAppendsAndDeleteRacesKeepDatabaseConsistent()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); using var first = await AdminAsync(database); using var second = await AdminAsync(database);
        var equipment = await EquipmentAsync(first);
        var responses = await Task.WhenAll(PostAsync(first, equipment.Id, Input), PostAsync(second, equipment.Id, Input));
        foreach (var response in responses) { Assert.Equal(HttpStatusCode.Created, response.StatusCode); response.Dispose(); }
        Assert.Equal(2, (await PageAsync(first, equipment.Id)).TotalCount);
        var empty = await EquipmentAsync(first); var me = (await first.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me"))!;
        await using (var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(database.ConnectionString)
            .AddInterceptors(new BeforeSave(async context => { await context.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM \"Equipment\" WHERE \"Id\" = {empty.Id}"); })).Options))
        {
            var result = await new MaintenanceService(db).CreateAsync(empty.Id, me.Id, Input, CancellationToken.None);
            Assert.Equal(MaintenanceOperationError.Conflict, result.Error);
        }
        var racing = await EquipmentAsync(first);
        await using (var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(database.ConnectionString)
            .AddInterceptors(new BeforeSave(async context => { await context.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO \"EquipmentMaintenanceRecords\" (\"Id\", \"EquipmentId\", \"PerformedOn\", \"Description\", \"CreatedByUserId\", \"CreatedAt\") VALUES ({Guid.NewGuid()}, {racing.Id}, {Input.PerformedOn!.Value}, {"Race"}, {me.Id}, {DateTime.UtcNow})"); })).Options))
        {
            var result = await new EquipmentService(db).DeleteAsync(racing.Id, CancellationToken.None);
            Assert.Equal(EquipmentOperationError.MaintenanceHistory, result.Error);
        }
        var simultaneous = await EquipmentAsync(first);
        var postTask = PostAsync(first, simultaneous.Id, Input);
        var deleteTask = SendAsync(second, HttpMethod.Delete, $"/api/equipment/{simultaneous.Id}");
        await Task.WhenAll(postTask, deleteTask);
        using var post = await postTask; using var delete = await deleteTask;
        Assert.Contains(post.StatusCode, new[] { HttpStatusCode.Created, HttpStatusCode.NotFound, HttpStatusCode.Conflict });
        Assert.Contains(delete.StatusCode, new[] { HttpStatusCode.NoContent, HttpStatusCode.Conflict });
        await using var scope = database.Factory.Services.CreateAsyncScope(); var verify = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await verify.EquipmentMaintenanceRecords.AnyAsync(r => !verify.Equipment.Any(e => e.Id == r.EquipmentId)));
        var exists = await verify.Equipment.AnyAsync(e => e.Id == simultaneous.Id);
        Assert.Equal(post.StatusCode == HttpStatusCode.Created, exists);
        Assert.Equal(exists ? 1 : 0, await verify.EquipmentMaintenanceRecords.CountAsync(r => r.EquipmentId == simultaneous.Id));
    }

    [PostgreSqlFact]
    public async Task UnrelatedDatabaseFailureRemainsSafe500AndProductionRequiresHttps()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); using var admin = await AdminAsync(database);
        var equipment = await EquipmentAsync(admin);
        (await PostAsync(admin, equipment.Id, Input)).EnsureSuccessStatusCode();
        await using (var scope = database.Factory.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.ExecuteSqlRawAsync("CREATE UNIQUE INDEX \"TestMaintenanceUnique\" ON \"EquipmentMaintenanceRecords\" (\"Description\")");
        using var failure = await PostAsync(admin, equipment.Id, Input);
        Assert.Equal(HttpStatusCode.InternalServerError, failure.StatusCode); Assert.DoesNotContain("TestMaintenanceUnique", await failure.Content.ReadAsStringAsync());
        await using var factory = new AuthenticationTestFactory(database.ConnectionString, "Production"); using var http = factory.CreateBrowser();
        http.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");
        foreach (var method in new[] { HttpMethod.Get, HttpMethod.Post })
        {
            using var response = await SendAsync(http, method, Path(equipment.Id), method == HttpMethod.Post ? Input : null, fresh: false);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode); Assert.True(response.Headers.CacheControl?.NoStore);
        }
        using var https = factory.CreateBrowser(https: true);
        Assert.Equal(HttpStatusCode.Unauthorized, (await https.GetAsync(Path(equipment.Id))).StatusCode);
    }

    private sealed class BeforeSave(Func<AppDbContext, Task> action) : SaveChangesInterceptor
    {
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        { await action((AppDbContext)eventData.Context!); return result; }
    }
    private sealed class CaptureCommands : DbCommandInterceptor
    {
        public List<string> Commands { get; } = [];
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        { Commands.Add(command.CommandText); return ValueTask.FromResult(result); }
    }
    private static async Task<List<string>> SnapshotAsync(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString); await connection.OpenAsync(); var values = new List<string>();
        foreach (var table in new[] { "AspNetUsers", "AspNetRoles", "AspNetUserRoles", "AspNetUserClaims", "AspNetRoleClaims", "AspNetUserLogins", "AspNetUserTokens", "Classrooms", "Equipment" })
        {
            await using var command = new NpgsqlCommand($"SELECT coalesce(jsonb_agg(to_jsonb(t) ORDER BY to_jsonb(t)::text)::text, '[]') FROM \"{table}\" t", connection);
            values.Add((string)(await command.ExecuteScalarAsync())!);
        }
        return values;
    }
    private static async Task<HttpClient> AdminAsync(AuthenticationTestDatabase database)
    {
        var client = database.Factory.CreateBrowser(); (await LoginAsync(client, await database.CreateUserAsync(AppRoles.Admin))).EnsureSuccessStatusCode(); return client;
    }
    private static async Task<EquipmentResponse> EquipmentAsync(HttpClient client)
    {
        using var response = await SendAsync(client, HttpMethod.Post, "/api/equipment", new { Name = "Вымышленный принтер", Type = "Printer", Status = "Active" });
        response.EnsureSuccessStatusCode(); return (await response.Content.ReadFromJsonAsync<EquipmentResponse>())!;
    }
    private static async Task<MaintenanceRecordPage> PageAsync(HttpClient client, Guid id, int page = 1, int pageSize = 20)
        => (await client.GetFromJsonAsync<MaintenanceRecordPage>(Path(id) + $"?page={page}&pageSize={pageSize}"))!;
    private static Task<HttpResponseMessage> PostAsync(HttpClient client, Guid id, object input) => SendAsync(client, HttpMethod.Post, Path(id), input);
    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path, object? body = null, TestCsrfToken? csrf = null, bool fresh = true)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null) request.Content = JsonContent.Create(body);
        if (method != HttpMethod.Get && fresh) csrf ??= await GetCsrfAsync(client);
        if (csrf is not null) request.Headers.Add(csrf.HeaderName, csrf.RequestToken);
        return await client.SendAsync(request);
    }
}
