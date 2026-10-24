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
using SchoolCRM.Application.Tickets;
using SchoolCRM.Domain.Equipment;
using SchoolCRM.Infrastructure.Identity;
using SchoolCRM.Infrastructure.Persistence;
using SchoolCRM.Infrastructure.Tickets;
using Xunit;
using static SchoolCRM.IntegrationTests.AuthenticationTestClient;

namespace SchoolCRM.IntegrationTests;

public sealed class TicketEndpointTests
{
    private static readonly CreateTicketRequest Input = new("  Не работает принтер  ", "  Ошибка печати\r\nПроверка <b>text</b>  ", "PrintersScanners", null, null);

    [PostgreSqlTheory]
    [InlineData(null, 401)] [InlineData("Teacher", 201)] [InlineData("Manager", 403)]
    [InlineData("Admin", 403)] [InlineData("Teacher,Manager", 201)] [InlineData("Admin,Teacher", 201)]
    public async Task OnlyTeachersCanCreateAndThereAreNoReadOrWorkflowEndpoints(string? roles, int status)
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        using var client = database.Factory.CreateBrowser();
        if (roles is not null) (await LoginAsync(client, await database.CreateUserAsync(roles.Split(',')))).EnsureSuccessStatusCode();
        using var response = await PostAsync(client, Input);
        Assert.Equal(status, (int)response.StatusCode); Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Null(response.Headers.Location);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await client.GetAsync("/api/tickets")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/tickets/" + Guid.NewGuid())).StatusCode);
        foreach (var method in new[] { HttpMethod.Put, HttpMethod.Patch, HttpMethod.Delete })
        {
            Assert.Equal(HttpStatusCode.MethodNotAllowed, (await SendAsync(client, method, "/api/tickets", Input)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(client, method, "/api/tickets/" + Guid.NewGuid(), Input)).StatusCode);
        }
        await using var scope = database.Factory.Services.CreateAsyncScope();
        Assert.Equal(status == 201 ? 1 : 0, await scope.ServiceProvider.GetRequiredService<AppDbContext>().Tickets.CountAsync());
    }

    [PostgreSqlTheory]
    [InlineData(false, false)] [InlineData(true, false)] [InlineData(false, true)] [InlineData(true, true)]
    public async Task CreationPersistsOnlyAllowedFieldsWithServerAttributionAndIndependentOptionalLinks(bool withRoom, bool withDevice)
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        using var admin = await SignedInAsync(database, AppRoles.Admin);
        var room = await RoomAsync(admin); var equipmentRoom = await RoomAsync(admin);
        var device = await EquipmentAsync(admin, equipmentRoom.Id);
        var teacher = await database.CreateUserAsync(AppRoles.Teacher);
        using var client = database.Factory.CreateBrowser(); (await LoginAsync(client, teacher)).EnsureSuccessStatusCode();
        var before = DateTime.UtcNow.AddSeconds(-1);
        using var response = await PostAsync(client, new { Input.Title, Input.Description, Input.Category,
            ClassroomId = withRoom ? (Guid?)room.Id : null, EquipmentId = withDevice ? (Guid?)device.Id : null,
            Id = Guid.NewGuid(), Number = "IT-999999", CreatedById = Guid.NewGuid(), AssignedToId = teacher.Id,
            Status = "Closed", Priority = "Critical", CreatedAt = DateTime.UnixEpoch, UpdatedAt = DateTime.UnixEpoch,
            ResolvedAt = DateTime.UnixEpoch, ClosedAt = DateTime.UnixEpoch });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode); Assert.Null(response.Headers.Location);
        var value = (await response.Content.ReadFromJsonAsync<TicketCreatedResponse>())!;
        Assert.Equal("IT-000001", value.Number); Assert.NotEqual(Guid.Empty, value.Id);
        Assert.Equal(Input.Title!.Trim(), value.Title); Assert.Equal(Input.Description!.Trim(), value.Description);
        Assert.Equal(Input.Category, value.Category); Assert.Equal("New", value.Status); Assert.Equal("Normal", value.Priority);
        Assert.Equal(withRoom ? room.Id : null, value.ClassroomId); Assert.Equal(withRoom ? room.Number : null, value.ClassroomNumber);
        Assert.Equal(withDevice ? device.Id : null, value.EquipmentId); Assert.Equal(withDevice ? device.Name : null, value.EquipmentName);
        Assert.Equal(DateTimeKind.Utc, value.CreatedAt.Kind); Assert.InRange(value.CreatedAt, before, DateTime.UtcNow);
        var json = await response.Content.ReadAsStringAsync();
        foreach (var secret in new[] { "passwordHash", "securityStamp", "concurrencyStamp", "email", "createdById", "assignedToId" }) Assert.DoesNotContain(secret, json);
        await using var scope = database.Factory.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var saved = await db.Tickets.AsNoTracking().SingleAsync();
        Assert.Equal(teacher.Id, saved.CreatedById); Assert.Equal(value.CreatedAt, saved.CreatedAt);
        Assert.Null(saved.AssignedToId); Assert.Null(saved.UpdatedAt); Assert.Null(saved.ResolvedAt); Assert.Null(saved.ClosedAt);
        Assert.Equal(device, await admin.GetFromJsonAsync<EquipmentResponse>($"/api/equipment/{device.Id}"));
    }

    [PostgreSqlFact]
    public async Task InvalidFieldsReferencesUuidAndJsonAre400AndNeverPersist()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); using var client = await SignedInAsync(database, AppRoles.Teacher);
        foreach (var input in new[] { Input with { Title = null }, Input with { Title = " \t " }, Input with { Title = new string('я', 201) },
            Input with { Title = "bad\0" }, Input with { Title = "bad\n" }, Input with { Description = null }, Input with { Description = " \r\n " },
            Input with { Description = new string('я', 4001) }, Input with { Description = "bad\u0001" },
            Input with { Category = null }, Input with { Category = "unknown" }, Input with { Category = "0" }, Input with { Category = "other" },
            Input with { ClassroomId = Guid.Empty }, Input with { EquipmentId = Guid.Empty }, Input with { ClassroomId = Guid.NewGuid() }, Input with { EquipmentId = Guid.NewGuid() } })
        {
            using var response = await PostAsync(client, input);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode); Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            Assert.Contains("errors", await response.Content.ReadAsStringAsync());
        }
        var csrf = await GetCsrfAsync(client);
        foreach (var body in new[] { "{", "{}", "{\"title\":\"a\",\"description\":\"b\",\"category\":0}",
            "{\"title\":\"a\",\"description\":\"b\",\"category\":\"Other\",\"equipmentId\":\"bad\"}",
            "{\"title\":\"a\",\"description\":\"b\",\"category\":\"Other\",\"classroomId\":\"bad\"}" })
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/tickets") { Content = new StringContent(body, Encoding.UTF8, "application/json") };
            request.Headers.Add(csrf.HeaderName, csrf.RequestToken);
            using var response = await client.SendAsync(request); Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
        await using var scope = database.Factory.Services.CreateAsyncScope(); Assert.Empty(await scope.ServiceProvider.GetRequiredService<AppDbContext>().Tickets.ToListAsync());
    }

    [PostgreSqlFact]
    public async Task CsrfIsIdentityBoundAndCannotBeBypassedWithTrailingSlash()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); using var client = await SignedInAsync(database, AppRoles.Teacher);
        using var other = await SignedInAsync(database, AppRoles.Teacher); using var anonymous = database.Factory.CreateBrowser();
        foreach (var path in new[] { "/api/tickets", "/api/tickets/" })
            foreach (var csrf in new TestCsrfToken?[] { null, new("invalid", "X-CSRF-TOKEN"), await GetCsrfAsync(other), await GetCsrfAsync(anonymous) })
            {
                using var response = await SendAsync(client, HttpMethod.Post, path, Input, csrf, fresh: false);
                Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode); Assert.True(response.Headers.CacheControl?.NoStore);
            }
        await using var scope = database.Factory.Services.CreateAsyncScope(); Assert.Empty(await scope.ServiceProvider.GetRequiredService<AppDbContext>().Tickets.ToListAsync());
        (await PostAsync(client, Input)).EnsureSuccessStatusCode();
    }

    [PostgreSqlFact]
    public async Task MustChangePasswordAndLogoutBlockCreation()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var account = await database.CreateUserAsync(AppRoles.Teacher);
        using var client = database.Factory.CreateBrowser(); (await LoginAsync(client, account)).EnsureSuccessStatusCode();
        await using (var scope = database.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>(); var user = await db.Users.SingleAsync(u => u.Id == account.Id);
            user.MustChangePassword = true; await db.SaveChangesAsync();
        }
        using var denied = await PostAsync(client, Input); Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Contains("password_change_required", await denied.Content.ReadAsStringAsync());
        (await LogoutAsync(client)).EnsureSuccessStatusCode(); Assert.Equal(HttpStatusCode.Unauthorized, (await PostAsync(client, Input)).StatusCode);
    }

    [PostgreSqlTheory]
    [InlineData(true)] [InlineData(false)]
    public async Task DisabledAndRevokedTeacherSessionsAreRejected(bool disabled)
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); var account = await database.CreateUserAsync(AppRoles.Teacher);
        using var client = database.Factory.CreateBrowser(); (await LoginAsync(client, account)).EnsureSuccessStatusCode(); var csrf = await GetCsrfAsync(client);
        await using (var scope = database.Factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(); var user = (await users.FindByIdAsync(account.Id.ToString()))!;
            if (disabled) { user.IsActive = false; Assert.True((await users.UpdateAsync(user)).Succeeded); }
            else Assert.True((await users.UpdateSecurityStampAsync(user)).Succeeded);
        }
        using var denied = await SendAsync(client, HttpMethod.Post, "/api/tickets", Input, csrf);
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
    }

    [PostgreSqlFact]
    public async Task ParallelRequestsPreserveEveryTicketAndGenerateUniqueNumbersBeyondSixDigits()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var clients = new List<HttpClient>();
        try
        {
            for (var i = 0; i < 8; i++) clients.Add(await SignedInAsync(database, AppRoles.Teacher));
            await using var scope = database.Factory.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.ExecuteSqlRawAsync("SELECT setval('\"TicketNumbers\"', 999998)");
            var responses = await Task.WhenAll(clients.Select((client, i) => PostAsync(client, Input with { Title = $"Заявка {i}" })));
            var results = new List<TicketCreatedResponse>();
            foreach (var response in responses)
            {
                using (response) { Assert.Equal(HttpStatusCode.Created, response.StatusCode); results.Add((await response.Content.ReadFromJsonAsync<TicketCreatedResponse>())!); }
            }
            Assert.Equal(8, results.Select(t => t.Number).Distinct().Count()); Assert.Equal(8, results.Select(t => t.Id).Distinct().Count());
            Assert.Contains(results, t => t.Number == "IT-999999"); Assert.Contains(results, t => t.Number == "IT-1000000");
            var saved = await db.Tickets.AsNoTracking().ToListAsync(); Assert.Equal(8, saved.Count);
            Assert.Equal(results.Select(t => t.Id).Order(), saved.Select(t => t.Id).Order());
            Assert.Equal(8, saved.Select(t => t.Title).Distinct().Count()); Assert.Equal(8, saved.Select(t => t.CreatedById).Distinct().Count());
        }
        finally { foreach (var client in clients) client.Dispose(); }
    }

    [PostgreSqlFact]
    public async Task TicketLinksRestrictDeletionWithoutChangingEquipmentOrMaintenanceBehavior()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); using var admin = await SignedInAsync(database, AppRoles.Admin);
        var room = await RoomAsync(admin); var device = await EquipmentAsync(admin); var empty = await EquipmentAsync(admin);
        var teacher = await database.CreateUserAsync(AppRoles.Teacher); using var client = database.Factory.CreateBrowser();
        (await LoginAsync(client, teacher)).EnsureSuccessStatusCode();
        (await PostAsync(client, Input with { ClassroomId = room.Id, EquipmentId = device.Id })).EnsureSuccessStatusCode();
        using var denied = await SendAsync(admin, HttpMethod.Delete, $"/api/equipment/{device.Id}"); Assert.Equal(HttpStatusCode.Conflict, denied.StatusCode);
        Assert.DoesNotContain("equipment_maintenance_exists", await denied.Content.ReadAsStringAsync());
        Assert.Equal(device, await admin.GetFromJsonAsync<EquipmentResponse>($"/api/equipment/{device.Id}"));
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(admin, HttpMethod.Delete, $"/api/equipment/{empty.Id}")).StatusCode);
        await using var scope = database.Factory.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        foreach (var (table, id) in new[] { ("Classrooms", room.Id), ("AspNetUsers", teacher.Id) })
        {
            var sql = $"DELETE FROM \"{table}\" WHERE \"Id\" = {{0}}";
            var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(sql, id));
            Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, error.SqlState);
        }
        Assert.Single(await db.Tickets.ToListAsync());
        var maintained = await EquipmentAsync(admin);
        (await SendAsync(admin, HttpMethod.Post, $"/api/equipment/{maintained.Id}/maintenance", new { PerformedOn = "2026-10-22", Description = "Проверка" })).EnsureSuccessStatusCode();
        using var oldConflict = await SendAsync(admin, HttpMethod.Delete, $"/api/equipment/{maintained.Id}");
        Assert.Equal(HttpStatusCode.Conflict, oldConflict.StatusCode); Assert.Contains("equipment_maintenance_exists", await oldConflict.Content.ReadAsStringAsync());
    }

    [PostgreSqlTheory]
    [InlineData("Equipment")] [InlineData("Classrooms")] [InlineData("AspNetUsers")]
    public async Task ReferenceDisappearingAfterPrecheckReturnsConflictAndLeavesNoPartialTicket(string table)
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); using var admin = await SignedInAsync(database, AppRoles.Admin);
        var room = await RoomAsync(admin); var device = await EquipmentAsync(admin); var author = await database.CreateUserAsync(AppRoles.Teacher);
        var id = table == "Equipment" ? device.Id : table == "Classrooms" ? room.Id : author.Id;
        // Only the fixed theory table names above reach this SQL identifier.
        var sql = $"DELETE FROM \"{table}\" WHERE \"Id\" = {{0}}";
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(database.ConnectionString)
            .AddInterceptors(new BeforeSave(context => context.Database.ExecuteSqlRawAsync(sql, id))).Options);
        var result = await new TicketService(db).CreateAsync(author.Id, Input with { ClassroomId = room.Id, EquipmentId = device.Id }, CancellationToken.None);
        Assert.Equal(TicketOperationError.Conflict, result.Error);
        Assert.Equal(0, await db.Tickets.CountAsync());
        // A sequence value consumed by the rejected save is not reused.
        (await LoginAsync(admin, await database.CreateUserAsync(AppRoles.Admin, AppRoles.Teacher))).EnsureSuccessStatusCode();
        using var next = await PostAsync(admin, Input); Assert.Equal(HttpStatusCode.Created, next.StatusCode);
        Assert.Equal("IT-000002", (await next.Content.ReadFromJsonAsync<TicketCreatedResponse>())!.Number);
    }

    [PostgreSqlFact]
    public async Task DeleteAfterPrecheckAndSimultaneousHttpCreateDeleteCannotProduceOrphans()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); using var admin = await SignedInAsync(database, AppRoles.Admin, AppRoles.Teacher);
        var author = (await admin.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me"))!.Id;
        var device = await EquipmentAsync(admin);
        await using (var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(database.ConnectionString)
            .AddInterceptors(new BeforeSave(context => context.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO \"Tickets\" (\"Id\", \"Number\", \"Title\", \"Description\", \"CreatedById\", \"EquipmentId\", \"Category\", \"Status\", \"Priority\", \"CreatedAt\") VALUES ({Guid.NewGuid()}, {"IT-999999"}, {"Race"}, {"Race"}, {author}, {device.Id}, {"Other"}, {"New"}, {"Normal"}, {DateTime.UtcNow})"))).Options))
        {
            var result = await new SchoolCRM.Infrastructure.Equipment.EquipmentService(db).DeleteAsync(device.Id, CancellationToken.None);
            Assert.Equal(EquipmentOperationError.Conflict, result.Error);
        }
        var racing = await EquipmentAsync(admin); using var teacher = await SignedInAsync(database, AppRoles.Teacher);
        var postTask = PostAsync(teacher, Input with { EquipmentId = racing.Id });
        var deleteTask = SendAsync(admin, HttpMethod.Delete, $"/api/equipment/{racing.Id}");
        await Task.WhenAll(postTask, deleteTask); using var post = await postTask; using var delete = await deleteTask;
        Assert.Contains(post.StatusCode, new[] { HttpStatusCode.Created, HttpStatusCode.BadRequest, HttpStatusCode.Conflict });
        Assert.Contains(delete.StatusCode, new[] { HttpStatusCode.NoContent, HttpStatusCode.Conflict });
        await using var scope = database.Factory.Services.CreateAsyncScope(); var verify = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await verify.Tickets.AnyAsync(t => t.EquipmentId != null && !verify.Equipment.Any(e => e.Id == t.EquipmentId)));
        var exists = await verify.Equipment.AnyAsync(e => e.Id == racing.Id);
        Assert.Equal(post.StatusCode == HttpStatusCode.Created, exists);
        Assert.Equal(exists ? 1 : 0, await verify.Tickets.CountAsync(t => t.EquipmentId == racing.Id));
    }

    [PostgreSqlFact]
    public async Task UpgradeFromMaintenancePreservesAllOldDataAndEnforcesConstraintsAndRepeatApplication()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); using var admin = await SignedInAsync(database, AppRoles.Admin, AppRoles.Teacher);
        var room = await RoomAsync(admin); var device = await EquipmentAsync(admin, room.Id);
        (await SendAsync(admin, HttpMethod.Post, $"/api/equipment/{device.Id}/maintenance", new { PerformedOn = "2026-10-22", Description = "До миграции" })).EnsureSuccessStatusCode();
        await using var scope = database.Factory.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.GetService<IMigrator>().MigrateAsync("20261023065739_EquipmentMaintenanceHistory");
        var before = await SnapshotAsync(database.ConnectionString);
        await db.Database.MigrateAsync(); await db.Database.MigrateAsync();
        Assert.Equal(before, await SnapshotAsync(database.ConnectionString)); Assert.False(db.Database.HasPendingModelChanges());
        Assert.Equal(6, (await db.Database.GetAppliedMigrationsAsync()).Count());
        (await PostAsync(admin, Input with { ClassroomId = room.Id, EquipmentId = device.Id })).EnsureSuccessStatusCode();
        (await PostAsync(admin, Input)).EnsureSuccessStatusCode();
        var tickets = await db.Tickets.AsNoTracking().OrderBy(t => t.Number).ToListAsync();
        Assert.Equal(new[] { "IT-000001", "IT-000002" }, tickets.Select(t => t.Number));
        foreach (var (field, value, code) in new[] { ("Number", "bad", PostgresErrorCodes.CheckViolation),
            ("Title", " \t\n ", PostgresErrorCodes.CheckViolation), ("Description", " \t\n ", PostgresErrorCodes.CheckViolation),
            ("Category", "Unknown", PostgresErrorCodes.CheckViolation), ("Status", "Unknown", PostgresErrorCodes.CheckViolation),
            ("Priority", "Unknown", PostgresErrorCodes.CheckViolation), ("Title", new string('x', 201), PostgresErrorCodes.StringDataRightTruncation),
            ("Description", new string('x', 4001), PostgresErrorCodes.StringDataRightTruncation), ("Number", "IT-000001", PostgresErrorCodes.UniqueViolation) })
        {
            var sql = $"UPDATE \"Tickets\" SET \"{field}\" = {{0}} WHERE \"Id\" = {{1}}";
            var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(sql, value, tickets[1].Id)); Assert.Equal(code, error.SqlState);
        }
        foreach (var field in new[] { "CreatedById", "AssignedToId", "ClassroomId", "EquipmentId" })
        {
            var sql = $"UPDATE \"Tickets\" SET \"{field}\" = {{0}}";
            var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(sql, Guid.NewGuid())); Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, error.SqlState);
        }
        foreach (var field in new[] { "Number", "Title", "Description", "Category", "Status", "Priority", "CreatedById", "CreatedAt" })
        {
            var sql = $"UPDATE \"Tickets\" SET \"{field}\" = NULL";
            var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(sql)); Assert.Equal(PostgresErrorCodes.NotNullViolation, error.SqlState);
        }
        await using var connection = new NpgsqlConnection(database.ConnectionString); await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT \"Category\" || ':' || \"Status\" || ':' || \"Priority\" FROM \"Tickets\" LIMIT 1", connection);
        Assert.Equal("PrintersScanners:New:Normal", await command.ExecuteScalarAsync());
        await using var types = new NpgsqlCommand("SELECT data_type FROM information_schema.columns WHERE table_name = 'Tickets' AND column_name = 'CreatedAt'", connection);
        Assert.Equal("timestamp with time zone", await types.ExecuteScalarAsync());
        Assert.Equal(before, await SnapshotAsync(database.ConnectionString));
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/auth/me")).StatusCode);
    }

    [PostgreSqlFact]
    public async Task UnrelatedSaveFailureIsSafe500AndDoesNotLeavePartiallySavedData()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); using var client = await SignedInAsync(database, AppRoles.Teacher);
        (await PostAsync(client, Input)).EnsureSuccessStatusCode();
        await using var scope = database.Factory.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlRawAsync("CREATE UNIQUE INDEX \"TestTicketFailure\" ON \"Tickets\" (\"Title\")");
        using var error = await PostAsync(client, Input); Assert.Equal(HttpStatusCode.InternalServerError, error.StatusCode);
        var json = await error.Content.ReadAsStringAsync(); Assert.DoesNotContain("TestTicketFailure", json); Assert.DoesNotContain("INSERT", json);
        Assert.Single(await db.Tickets.ToListAsync());
        using var next = await PostAsync(client, Input with { Title = "Другая проблема" }); next.EnsureSuccessStatusCode();
        Assert.Equal("IT-000003", (await next.Content.ReadFromJsonAsync<TicketCreatedResponse>())!.Number);
    }

    [PostgreSqlFact]
    public async Task ProductionRequiresHttpsAndRejectsForgedForwardedScheme()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); await using var factory = new AuthenticationTestFactory(database.ConnectionString, "Production");
        using var http = factory.CreateBrowser(); http.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");
        using var denied = await SendAsync(http, HttpMethod.Post, "/api/tickets", Input, fresh: false);
        Assert.Equal(HttpStatusCode.BadRequest, denied.StatusCode); Assert.True(denied.Headers.CacheControl?.NoStore);
        using var https = factory.CreateBrowser(https: true); var account = await database.CreateUserAsync(AppRoles.Teacher);
        (await LoginAsync(https, account)).EnsureSuccessStatusCode();
        using var accepted = await PostAsync(https, Input); Assert.Equal(HttpStatusCode.Created, accepted.StatusCode); Assert.True(accepted.Headers.CacheControl?.NoStore);
    }

    private sealed class BeforeSave(Func<AppDbContext, Task> action) : SaveChangesInterceptor
    {
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        { await action((AppDbContext)eventData.Context!); return result; }
    }
    private static async Task<string[]> SnapshotAsync(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString); await connection.OpenAsync(); var values = new List<string>();
        foreach (var table in new[] { "AspNetUsers", "AspNetRoles", "AspNetUserRoles", "AspNetUserClaims", "AspNetRoleClaims", "AspNetUserLogins", "AspNetUserTokens", "Classrooms", "Equipment", "EquipmentMaintenanceRecords" })
        {
            await using var command = new NpgsqlCommand($"SELECT coalesce(jsonb_agg(to_jsonb(t) ORDER BY to_jsonb(t)::text)::text, '[]') FROM \"{table}\" t", connection);
            values.Add((string)(await command.ExecuteScalarAsync())!);
        }
        return values.ToArray();
    }
    private static async Task<HttpClient> SignedInAsync(AuthenticationTestDatabase database, params string[] roles)
    {
        var client = database.Factory.CreateBrowser(); (await LoginAsync(client, await database.CreateUserAsync(roles))).EnsureSuccessStatusCode(); return client;
    }
    private static async Task<ClassroomResponse> RoomAsync(HttpClient admin)
    {
        using var response = await SendAsync(admin, HttpMethod.Post, "/api/classrooms", new { Number = Guid.NewGuid().ToString("N") });
        response.EnsureSuccessStatusCode(); return (await response.Content.ReadFromJsonAsync<ClassroomResponse>())!;
    }
    private static async Task<EquipmentResponse> EquipmentAsync(HttpClient admin, Guid? classroomId = null)
    {
        using var response = await SendAsync(admin, HttpMethod.Post, "/api/equipment", new { Name = "Вымышленный принтер", Type = "Printer", Status = "Active", ClassroomId = classroomId });
        response.EnsureSuccessStatusCode(); return (await response.Content.ReadFromJsonAsync<EquipmentResponse>())!;
    }
    private static Task<HttpResponseMessage> PostAsync(HttpClient client, object input) => SendAsync(client, HttpMethod.Post, "/api/tickets", input);
    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path, object? body = null, TestCsrfToken? csrf = null, bool fresh = true)
    {
        using var request = new HttpRequestMessage(method, path); if (body is not null) request.Content = JsonContent.Create(body);
        if (method != HttpMethod.Get && fresh) csrf ??= await GetCsrfAsync(client);
        if (csrf is not null) request.Headers.Add(csrf.HeaderName, csrf.RequestToken);
        return await client.SendAsync(request);
    }
}
