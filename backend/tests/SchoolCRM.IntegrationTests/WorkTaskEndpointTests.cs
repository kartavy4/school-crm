using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SchoolCRM.Application.Authentication;
using SchoolCRM.Application.Tasks;
using SchoolCRM.Domain.Classrooms;
using SchoolCRM.Domain.Equipment;
using SchoolCRM.Domain.Tickets;
using SchoolCRM.Infrastructure.Persistence;
using SchoolCRM.Infrastructure.Tasks;
using SchoolCRM.Tests;
using Xunit;
using static SchoolCRM.IntegrationTests.AuthenticationTestClient;

namespace SchoolCRM.IntegrationTests;

public sealed class WorkTaskEndpointTests
{
    private static CreateWorkTaskRequest Input(Guid assignee) => new(" Проверить сеть ", " Описание\r\nВторая\tстрока ", assignee, "High", new(2026, 1, 1), null);

    [PostgreSqlTheory]
    [InlineData(null, 401, 401)] [InlineData("Teacher", 403, 403)] [InlineData("Admin", 403, 200)]
    [InlineData("Manager", 201, 200)] [InlineData("Manager,Admin", 201, 200)]
    [InlineData("Manager,Teacher", 201, 200)] [InlineData("Admin,Teacher", 403, 200)]
    public async Task EndpointPoliciesAndUnsupportedWrites(string? roles, int create, int read)
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); var candidate = await database.CreateUserAsync(AppRoles.Admin);
        using var client = database.Factory.CreateBrowser();
        if (roles is not null) (await LoginAsync(client, await database.CreateUserAsync(roles.Split(',')))).EnsureSuccessStatusCode();
        using var response = await Send(client, HttpMethod.Post, "/api/work-tasks", Input(candidate.Id));
        Assert.Equal(create, (int)response.StatusCode); Assert.True(response.Headers.CacheControl?.NoStore);
        foreach (var path in new[] { "/api/work-tasks", $"/api/work-tasks/{Guid.NewGuid()}" })
        {
            using var get = await client.GetAsync(path); Assert.Equal(read == 200 && path != "/api/work-tasks" ? 404 : read, (int)get.StatusCode);
            Assert.True(get.Headers.CacheControl?.NoStore);
        }
        foreach (var path in new[] { "/api/work-tasks/assignees", "/api/work-tasks/equipment" })
            Assert.Equal(roles is null ? 401 : roles.Contains("Manager") ? 200 : 403, (int)(await client.GetAsync(path)).StatusCode);
        foreach (var method in new[] { HttpMethod.Put, HttpMethod.Patch, HttpMethod.Delete })
            Assert.Equal(HttpStatusCode.MethodNotAllowed, (await Send(client, method, $"/api/work-tasks/{Guid.NewGuid()}")).StatusCode);
        await using var scope = database.Factory.Services.CreateAsyncScope();
        Assert.Equal(create == 201 ? 1 : 0, await scope.ServiceProvider.GetRequiredService<AppDbContext>().WorkTasks.CountAsync());
    }

    [PostgreSqlFact]
    public async Task CreationUsesOnlyAllowedFieldsAndReturnsPersistedSafeDto()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); var manager = await database.CreateUserAsync(AppRoles.Manager);
        var candidate = await database.CreateUserAsync(AppRoles.Admin); using var client = await Browser(database, manager);
        var device = await SeedEquipment(database); var before = DateTime.UtcNow;
        using var response = await Send(client, HttpMethod.Post, "/api/work-tasks", new { Title = " Название ", Description = " Описание\nСтрока ",
            AssignedToId = candidate.Id, Priority = "Critical", DueDate = "2020-02-29", EquipmentId = device.Id,
            Id = Guid.NewGuid(), CreatedById = candidate.Id, Status = "Completed", CreatedAt = DateTime.UnixEpoch,
            UpdatedAt = DateTime.UnixEpoch, CompletedAt = DateTime.UnixEpoch });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var value = (await response.Content.ReadFromJsonAsync<WorkTaskDetail>())!;
        Assert.Equal($"/api/work-tasks/{value.Id}", response.Headers.Location?.OriginalString);
        Assert.Equal(value, await client.GetFromJsonAsync<WorkTaskDetail>(response.Headers.Location));
        Assert.Equal(manager.Id, value.CreatedBy.Id); Assert.Equal(candidate.Id, value.AssignedTo.Id);
        Assert.Equal("New", value.Status); Assert.Equal("Critical", value.Priority); Assert.Equal("Название", value.Title);
        Assert.Equal("Описание\nСтрока", value.Description); Assert.Equal(new DateOnly(2020, 2, 29), value.DueDate);
        Assert.Equal(new WorkTaskEquipment(device.Id, device.Name, "101"), value.Equipment);
        Assert.InRange(value.CreatedAt, before.AddSeconds(-1), DateTime.UtcNow); Assert.Equal(DateTimeKind.Utc, value.CreatedAt.Kind);
        Assert.Null(value.UpdatedAt); Assert.Null(value.CompletedAt);
        var json = await response.Content.ReadAsStringAsync();
        foreach (var secret in new[] { "email", "passwordHash", "securityStamp", "concurrencyStamp", "userName" }) Assert.DoesNotContain(secret, json);
        await using var scope = database.Factory.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(device.UpdatedAt, (await db.Equipment.SingleAsync()).UpdatedAt);
        Assert.Equal(device.Status, (await db.Equipment.SingleAsync()).Status);
    }

    [PostgreSqlFact]
    public async Task OwnershipScopesCountsAndMultiRolePermissionsAreIndependent()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var manager = await database.CreateUserAsync(AppRoles.Manager, AppRoles.Teacher); var otherManager = await database.CreateUserAsync(AppRoles.Manager);
        var admin = await database.CreateUserAsync(AppRoles.Admin, AppRoles.Teacher); var otherAdmin = await database.CreateUserAsync(AppRoles.Admin);
        var combined = await database.CreateUserAsync(AppRoles.Manager, AppRoles.Admin);
        using var m = await Browser(database, manager); using var m2 = await Browser(database, otherManager);
        using var a = await Browser(database, admin); using var a2 = await Browser(database, otherAdmin); using var both = await Browser(database, combined);
        var first = await Create(m, Input(admin.Id)); var second = await Create(m2, Input(otherAdmin.Id));
        var assignedBoth = await Create(m, Input(combined.Id)); var createdBoth = await Create(both, Input(admin.Id));
        var self = await Create(both, Input(combined.Id));
        Assert.Equal(2, (await m.GetFromJsonAsync<WorkTaskPage>("/api/work-tasks"))!.TotalCount);
        Assert.Equal(2, (await a.GetFromJsonAsync<WorkTaskPage>("/api/work-tasks"))!.TotalCount);
        foreach (var (client, task) in new[] { (m2, first), (a2, first), (m, second), (a, second), (both, first) })
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/work-tasks/{task.Id}")).StatusCode);
        foreach (var (client, task) in new[] { (m, first), (a, first), (both, assignedBoth), (both, createdBoth), (both, self) })
            Assert.Equal(task, await client.GetFromJsonAsync<WorkTaskDetail>($"/api/work-tasks/{task.Id}"));
        Assert.Equal(HttpStatusCode.Forbidden, (await m.GetAsync("/api/work-tasks?scope=assigned")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await a.GetAsync("/api/work-tasks?scope=created")).StatusCode);
        var made = (await both.GetFromJsonAsync<WorkTaskPage>("/api/work-tasks?scope=created"))!;
        var assigned = (await both.GetFromJsonAsync<WorkTaskPage>("/api/work-tasks?scope=assigned"))!;
        Assert.Equal(new[] { createdBoth.Id, self.Id }.Order(), made.Items.Select(t => t.Id).Order());
        Assert.Equal(new[] { assignedBoth.Id, self.Id }.Order(), assigned.Items.Select(t => t.Id).Order());
        Assert.Equal(2, (await both.GetFromJsonAsync<WorkTaskPage>("/api/work-tasks"))!.TotalCount);
        // Being Manager doesn't grant access to another teacher's tickets or the Admin-only assignment endpoint.
        Assert.Equal(HttpStatusCode.Forbidden, (await m2.GetAsync("/api/tickets")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await m.GetAsync("/api/tickets/assignees")).StatusCode);
    }

    [PostgreSqlFact]
    public async Task ValidationJsonDatesEnumsAndIdentifiersNeverPersistInvalidRows()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); var admin = await database.CreateUserAsync(AppRoles.Admin);
        using var manager = await Browser(database, await database.CreateUserAsync(AppRoles.Manager)); var input = Input(admin.Id);
        foreach (var invalid in new[] { input with { Title = null }, input with { Title = " \t " }, input with { Title = "x\n" }, input with { Title = "x\0" },
            input with { Title = new string('я', 201) }, input with { Description = new string('я', 4001) }, input with { Description = "x\u0085" },
            input with { AssignedToId = Guid.Empty }, input with { EquipmentId = Guid.Empty }, input with { DueDate = null },
            input with { Priority = null }, input with { Priority = "0" }, input with { Priority = "normal" }, input with { Priority = "Unknown" } })
            Assert.Equal(HttpStatusCode.BadRequest, (await Send(manager, HttpMethod.Post, "/api/work-tasks", invalid)).StatusCode);
        var csrf = await GetCsrfAsync(manager);
        foreach (var body in new[] { "{}", "{", "{\"priority\":0}", "{\"assignedToId\":\"bad\"}", "{\"equipmentId\":\"bad\"}",
            "{\"dueDate\":\"2026-02-30\"}", "{\"dueDate\":\"2026-01-01T00:00:00Z\"}",
            $"{{\"title\":\"a\",\"priority\":\"Normal\",\"assignedToId\":\"{admin.Id}\"}}" })
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/work-tasks") { Content = new StringContent(body, Encoding.UTF8, "application/json") };
            request.Headers.Add(csrf.HeaderName, csrf.RequestToken); using var response = await manager.SendAsync(request);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode); Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        }
        foreach (var query in new[] { "page=0", "page=1000001", "page=bad", "pageSize=101", "pageSize=0", "scope=all", "scope=Created" })
            Assert.Equal(HttpStatusCode.BadRequest, (await manager.GetAsync("/api/work-tasks?" + query)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await manager.GetAsync("/api/work-tasks/not-a-uuid")).StatusCode);
        await using var scope = database.Factory.Services.CreateAsyncScope(); Assert.Empty(await scope.ServiceProvider.GetRequiredService<AppDbContext>().WorkTasks.ToListAsync());
    }

    [PostgreSqlFact]
    public async Task CsrfIsFreshIdentityBoundAndRequiredForBothRouteSpellings()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); using var manager = await Browser(database, await database.CreateUserAsync(AppRoles.Manager));
        using var other = await Browser(database, await database.CreateUserAsync(AppRoles.Manager)); var admin = await database.CreateUserAsync(AppRoles.Admin);
        foreach (var path in new[] { "/api/work-tasks", "/api/work-tasks/" })
            foreach (var csrf in new TestCsrfToken?[] { null, new("bad", "X-CSRF-TOKEN"), await GetCsrfAsync(other) })
                Assert.Equal(HttpStatusCode.BadRequest, (await Send(manager, HttpMethod.Post, path, Input(admin.Id), csrf, false)).StatusCode);
        var saved = await Create(manager, Input(admin.Id)); Assert.Equal("New", saved.Status);
        await using var scope = database.Factory.Services.CreateAsyncScope(); Assert.Single(await scope.ServiceProvider.GetRequiredService<AppDbContext>().WorkTasks.ToListAsync());
    }

    [PostgreSqlTheory]
    [InlineData("disabled", 401)] [InlineData("revoked", 401)] [InlineData("password", 403)]
    public async Task SessionGuardsProtectEveryTaskOperation(string kind, int status)
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); var account = await database.CreateUserAsync(AppRoles.Manager, AppRoles.Admin);
        using var client = await Browser(database, account); var task = await Create(client, Input(account.Id)); var csrf = await GetCsrfAsync(client);
        await using var scope = database.Factory.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>(); var user = await db.Users.SingleAsync(u => u.Id == account.Id);
        if (kind == "disabled") user.IsActive = false; else if (kind == "revoked") user.SecurityStamp = Guid.NewGuid().ToString(); else user.MustChangePassword = true;
        await db.SaveChangesAsync();
        foreach (var path in new[] { "/api/work-tasks", $"/api/work-tasks/{task.Id}", "/api/work-tasks/assignees", "/api/work-tasks/equipment" })
            Assert.Equal(status, (int)(await client.GetAsync(path)).StatusCode);
        Assert.Equal(status, (int)(await Send(client, HttpMethod.Post, "/api/work-tasks", Input(account.Id), csrf, false)).StatusCode);
    }

    [PostgreSqlFact]
    public async Task CandidatesAreOnlyActiveAdminsWithPaginatedSafeSearchAndEquipmentLookup()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); using var manager = await Browser(database, await database.CreateUserAsync(AppRoles.Manager));
        var admin = await database.CreateUserAsync(AppRoles.Admin); var combined = await database.CreateUserAsync(AppRoles.Admin, AppRoles.Manager);
        var teacherAdmin = await database.CreateUserAsync(AppRoles.Teacher, AppRoles.Admin); var disabled = await database.CreateUserAsync(AppRoles.Admin);
        var teacher = await database.CreateUserAsync(AppRoles.Teacher); var onlyManager = await database.CreateUserAsync(AppRoles.Manager);
        var device = await SeedEquipment(database);
        await using var scope = database.Factory.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.Users.SingleAsync(u => u.Id == disabled.Id)).IsActive = false; await db.SaveChangesAsync();
        var candidates = (await manager.GetFromJsonAsync<WorkTaskAssigneePage>("/api/work-tasks/assignees?pageSize=100"))!;
        Assert.Equal(new[] { admin.Id, combined.Id, teacherAdmin.Id }.Order(), candidates.Items.Select(u => u.Id).Order());
        Assert.Equal(3, candidates.TotalCount); Assert.Single((await manager.GetFromJsonAsync<WorkTaskAssigneePage>("/api/work-tasks/assignees?page=2&pageSize=1"))!.Items);
        Assert.Equal(0, (await manager.GetFromJsonAsync<WorkTaskAssigneePage>("/api/work-tasks/assignees?search=%25"))!.TotalCount);
        foreach (var id in new[] { disabled.Id, teacher.Id, onlyManager.Id, Guid.NewGuid() })
            Assert.Equal(HttpStatusCode.Conflict, (await Send(manager, HttpMethod.Post, "/api/work-tasks", Input(id))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(manager, HttpMethod.Post, "/api/work-tasks", Input(admin.Id) with { EquipmentId = Guid.NewGuid() })).StatusCode);
        foreach (var id in new[] { admin.Id, combined.Id, teacherAdmin.Id }) await Create(manager, Input(id));
        var devices = (await manager.GetFromJsonAsync<WorkTaskEquipmentPage>("/api/work-tasks/equipment?search=101"))!;
        Assert.Equal(new WorkTaskEquipment(device.Id, device.Name, "101"), Assert.Single(devices.Items));
        foreach (var path in new[] { "assignees", "equipment" })
        {
            using var response = await manager.GetAsync($"/api/work-tasks/{path}"); var json = await response.Content.ReadAsStringAsync();
            foreach (var secret in new[] { "email", "userName", "securityStamp", "password", "ipAddress", "notes" }) Assert.DoesNotContain(secret, json);
            Assert.Equal(HttpStatusCode.BadRequest, (await manager.GetAsync($"/api/work-tasks/{path}?pageSize=101")).StatusCode);
        }
        // Equipment management is still Admin-only.
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(manager, HttpMethod.Post, "/api/equipment", new { Name = "X", Type = "Other", Status = "Active" })).StatusCode);
    }

    [PostgreSqlTheory]
    [InlineData(false)] [InlineData(true)]
    public async Task LocksSerializeConcurrentDisableAndRoleRemovalAndRejectAlreadyChangedCandidates(bool removeRole)
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); var author = await database.CreateUserAsync(AppRoles.Manager); var candidate = await database.CreateUserAsync(AppRoles.Admin);
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously); var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var assigning = Context(database, new BeforeSave(async _ => { ready.TrySetResult(); await release.Task.WaitAsync(TimeSpan.FromSeconds(10)); }));
        var creation = new WorkTaskService(assigning, new SchoolCalendar(TimeProvider.System, TimeZoneInfo.FindSystemTimeZoneById("Asia/Yekaterinburg"))).CreateAsync(author.Id, Input(candidate.Id), default);
        await ready.Task.WaitAsync(TimeSpan.FromSeconds(10)); await using var competing = Context(database);
        var change = removeRole ? competing.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM \"AspNetUserRoles\" WHERE \"UserId\" = {candidate.Id}")
            : competing.Database.ExecuteSqlInterpolatedAsync($"UPDATE \"AspNetUsers\" SET \"IsActive\" = false WHERE \"Id\" = {candidate.Id}");
        try { Assert.NotSame(change, await Task.WhenAny(change, Task.Delay(150))); } finally { release.TrySetResult(); }
        Assert.Null((await creation).Error); await change;
        Assert.Equal(WorkTaskError.InvalidAssignee, (await new WorkTaskService(competing, new SchoolCalendar(TimeProvider.System, TimeZoneInfo.FindSystemTimeZoneById("Asia/Yekaterinburg"))).CreateAsync(author.Id, Input(candidate.Id), default)).Error);
        Assert.Single(await competing.WorkTasks.ToListAsync());
    }

    [PostgreSqlFact]
    public async Task EquipmentFkRaceIs409AndUnrelatedFailureIsSafe500WithoutPartialCreation()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); var author = await database.CreateUserAsync(AppRoles.Manager); var admin = await database.CreateUserAsync(AppRoles.Admin); var device = await SeedEquipment(database);
        await using var racing = Context(database, new BeforeSave(async _ => { await using var other = Context(database); await other.Equipment.Where(e => e.Id == device.Id).ExecuteDeleteAsync(); }));
        var result = await new WorkTaskService(racing, new SchoolCalendar(TimeProvider.System, TimeZoneInfo.FindSystemTimeZoneById("Asia/Yekaterinburg"))).CreateAsync(author.Id, Input(admin.Id) with { EquipmentId = device.Id }, default);
        Assert.Equal(WorkTaskError.Conflict, result.Error); Assert.Empty(await racing.WorkTasks.AsNoTracking().ToListAsync());
        using var manager = await Browser(database, author); await Create(manager, Input(admin.Id));
        await using var db = Context(database); await db.Database.ExecuteSqlRawAsync("CREATE UNIQUE INDEX \"TestWorkTaskFailure\" ON \"WorkTasks\" (\"Title\")");
        using var failed = await Send(manager, HttpMethod.Post, "/api/work-tasks", Input(admin.Id)); Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
        var json = await failed.Content.ReadAsStringAsync(); Assert.DoesNotContain("TestWorkTaskFailure", json); Assert.DoesNotContain("INSERT", json); Assert.DoesNotContain("Npgsql", json);
        Assert.Single(await db.WorkTasks.ToListAsync()); await Create(manager, Input(admin.Id) with { Title = "Другое" });
    }

    [PostgreSqlFact]
    public async Task StablePagesUseTwoProjectedQueriesAndCalendarDatesRoundTripIncludingBoundaries()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); var author = await database.CreateUserAsync(AppRoles.Manager); var admin = await database.CreateUserAsync(AppRoles.Admin);
        using var manager = await Browser(database, author); var device = await SeedEquipment(database);
        foreach (var date in new[] { new DateOnly(2000, 2, 29), DateOnly.MinValue, DateOnly.MaxValue })
            Assert.Equal(date, (await Create(manager, Input(admin.Id) with { DueDate = date, EquipmentId = device.Id })).DueDate);
        await using var db = Context(database); await db.Database.ExecuteSqlRawAsync("UPDATE \"WorkTasks\" SET \"CreatedAt\" = '2026-10-28T00:00:00Z'");
        var sorted = await db.WorkTasks.OrderByDescending(t => t.Id).Select(t => t.Id).ToListAsync();
        var commands = new ReadCommands(); await using var projected = Context(database, commands);
        var service = new WorkTaskService(projected, new SchoolCalendar(TimeProvider.System, TimeZoneInfo.FindSystemTimeZoneById("Asia/Yekaterinburg")));
        for (var i = 0; i < 3; i++)
        {
            commands.Sql.Clear(); var page = await service.ListAsync(author.Id, new(i + 1, 1, "created"), default);
            Assert.Equal(sorted[i], Assert.Single(page.Items).Id); Assert.Equal(3, page.TotalCount);
            Assert.Equal(2, commands.Sql.Count); Assert.Contains("JOIN", commands.Sql[1]); Assert.Contains("LIMIT", commands.Sql[1]);
            Assert.DoesNotContain("PasswordHash", string.Join(";", commands.Sql)); Assert.DoesNotContain("Description", string.Join(";", commands.Sql));
        }
        var empty = await service.ListAsync(Guid.NewGuid(), new(1, 20, "assigned"), default); Assert.Equal(0, empty.TotalCount); Assert.Empty(empty.Items);
        await using var connection = new NpgsqlConnection(database.ConnectionString); await connection.OpenAsync();
        await using var dates = new NpgsqlCommand("SELECT count(*)::int FROM \"WorkTasks\" WHERE NOT isfinite(\"DueDate\")", connection);
        Assert.Equal(0, await dates.ExecuteScalarAsync());
    }

    [PostgreSqlFact]
    public async Task Stage44MigrationIsAdditiveRepeatableAndPreservesAllOldTablesBytesSequenceAndXmin()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); var owner = await database.CreateUserAsync(AppRoles.Manager, AppRoles.Admin, AppRoles.Teacher);
        var device = await SeedEquipment(database); await using var db = Context(database);
        db.EquipmentMaintenanceRecords.Add(EquipmentMaintenanceRecord.Create(device.Id, new(2026, 1, 1), "До миграции", owner.Id));
        var ticket = Ticket.Create(42, "Прежняя заявка", "Описание", TicketCategory.Other, owner.Id, device.ClassroomId, device.Id);
        db.Tickets.Add(ticket); db.TicketHistoryEntries.Add(TicketHistoryEntry.Created(ticket));
        db.TicketComments.Add(TicketComment.Create(ticket.Id, owner.Id, "Комментарий"));
        db.TicketAttachments.Add(TicketAttachment.Create(ticket.Id, owner.Id, "test.png", "image/png", TicketImageFixtures.Png()));
        await db.SaveChangesAsync(); await db.Database.ExecuteSqlRawAsync("SELECT setval('\"TicketNumbers\"', 42)");
        var migrator = db.GetService<IMigrator>(); await migrator.MigrateAsync("20261027052222_TicketAttachments");
        var before = await Snapshot(database.ConnectionString);
        var script = migrator.GenerateScript("20261027052222_TicketAttachments");
        Assert.Contains("CREATE TABLE \"WorkTasks\"", script); Assert.DoesNotContain("DROP TABLE", script); Assert.DoesNotContain("ALTER TABLE", script); Assert.DoesNotContain("TicketNumbers", script);
        await db.Database.MigrateAsync(); await db.Database.MigrateAsync(); Assert.False(db.Database.HasPendingModelChanges());
        Assert.Equal(10, (await db.Database.GetAppliedMigrationsAsync()).Count()); Assert.Equal(before, await Snapshot(database.ConnectionString));
        using var client = await Browser(database, owner); var task = await Create(client, Input(owner.Id) with { EquipmentId = device.Id });
        Assert.Equal(before, await Snapshot(database.ConnectionString));
        foreach (var (field, value, code) in new[] { ("Title", " \t ", PostgresErrorCodes.CheckViolation), ("Title", "x\n", PostgresErrorCodes.CheckViolation),
            ("Description", "x\u0001", PostgresErrorCodes.CheckViolation), ("Description", " ", PostgresErrorCodes.CheckViolation),
            ("Priority", "Unknown", PostgresErrorCodes.CheckViolation), ("Status", "Unknown", PostgresErrorCodes.CheckViolation),
            ("Title", new string('x', 201), PostgresErrorCodes.StringDataRightTruncation), ("Description", new string('x', 4001), PostgresErrorCodes.StringDataRightTruncation) })
        {
            var sql = $"UPDATE \"WorkTasks\" SET \"{field}\" = {{0}} WHERE \"Id\" = {{1}}";
            Assert.Equal(code, (await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(sql, value, task.Id))).SqlState);
        }
        foreach (var field in new[] { "Title", "CreatedById", "AssignedToId", "Priority", "Status", "DueDate", "CreatedAt" })
        {
            var sql = $"UPDATE \"WorkTasks\" SET \"{field}\" = NULL";
            Assert.Equal(PostgresErrorCodes.NotNullViolation, (await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(sql))).SqlState);
        }
        foreach (var field in new[] { "CreatedById", "AssignedToId", "EquipmentId" })
        {
            var sql = $"UPDATE \"WorkTasks\" SET \"{field}\" = {{0}}";
            Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, (await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(sql, Guid.NewGuid()))).SqlState);
        }
        Assert.All(db.Model.FindEntityType(typeof(Domain.Tasks.WorkTask))!.GetForeignKeys(), fk => Assert.Equal(DeleteBehavior.Restrict, fk.DeleteBehavior));
        // A fresh assignee and device have no other incoming FKs; WorkTasks alone must retain them.
        var fresh = await database.CreateUserAsync(AppRoles.Admin); var freshDevice = await SeedEquipment(database); await Create(client, Input(fresh.Id) with { EquipmentId = freshDevice.Id });
        foreach (var (table, key) in new[] { ("AspNetUsers", fresh.Id), ("Equipment", freshDevice.Id) })
        {
            var sql = $"DELETE FROM \"{table}\" WHERE \"Id\" = {{0}}";
            Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, (await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(sql, key))).SqlState);
        }
    }

    [PostgreSqlFact]
    public async Task ProductionHttpsAndOpenApiContractsArePreserved()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); await using var factory = new AuthenticationTestFactory(database.ConnectionString, "Production");
        var owner = await database.CreateUserAsync(AppRoles.Manager, AppRoles.Admin); using var http = factory.CreateBrowser(); http.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");
        Assert.Equal(HttpStatusCode.BadRequest, (await http.GetAsync("/api/work-tasks")).StatusCode);
        using var https = factory.CreateBrowser(https: true); (await LoginAsync(https, owner)).EnsureSuccessStatusCode(); await Create(https, Input(owner.Id));
        using var dev = database.Factory.CreateBrowser(); using var document = System.Text.Json.JsonDocument.Parse(await dev.GetStringAsync("/api/openapi/v1.json"));
        var paths = document.RootElement.GetProperty("paths"); Assert.True(paths.TryGetProperty("/api/work-tasks", out _));
        var properties = document.RootElement.GetProperty("components").GetProperty("schemas").GetProperty("CreateWorkTaskRequest").GetProperty("properties");
        Assert.Equal(new[] { "assignedToId", "description", "dueDate", "equipmentId", "priority", "title" }, properties.EnumerateObject().Select(p => p.Name).Order());
    }

    private static AppDbContext Context(AuthenticationTestDatabase database, params IInterceptor[] interceptors)
        => new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(database.ConnectionString).AddInterceptors(interceptors).Options);
    private sealed class BeforeSave(Func<AppDbContext, Task> action) : SaveChangesInterceptor
    {
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        { await action((AppDbContext)eventData.Context!); return result; }
    }
    private sealed class ReadCommands : DbCommandInterceptor
    {
        public List<string> Sql { get; } = [];
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        { Sql.Add(command.CommandText); return ValueTask.FromResult(result); }
    }
    private static async Task<string[]> Snapshot(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString); await connection.OpenAsync(); var result = new List<string>();
        foreach (var table in new[] { "AspNetUsers", "AspNetRoles", "AspNetUserRoles", "AspNetUserClaims", "AspNetRoleClaims", "AspNetUserLogins", "AspNetUserTokens",
            "Classrooms", "Equipment", "EquipmentMaintenanceRecords", "Tickets", "TicketComments", "TicketHistoryEntries", "TicketAttachments" })
        {
            await using var command = new NpgsqlCommand($"SELECT coalesce(jsonb_agg(to_jsonb(t) ORDER BY to_jsonb(t)::text)::text, '[]') FROM \"{table}\" t", connection);
            result.Add((string)(await command.ExecuteScalarAsync())!);
        }
        foreach (var sql in new[] { "SELECT last_value::text || ':' || is_called::text FROM \"TicketNumbers\"", "SELECT coalesce(string_agg(\"Id\"::text || ':' || xmin::text, ',' ORDER BY \"Id\"), '') FROM \"Tickets\"" })
        { await using var command = new NpgsqlCommand(sql, connection); result.Add((string)(await command.ExecuteScalarAsync())!); }
        return result.ToArray();
    }
    private static async Task<Domain.Equipment.Equipment> SeedEquipment(AuthenticationTestDatabase database)
    {
        await using var db = Context(database); var room = Classroom.Create("101" + Guid.NewGuid().ToString("N")[..4], null, null, null);
        // Keep the desired visible room signature deterministic while allowing a second fixture device.
        if (await db.Classrooms.AnyAsync()) room = await db.Classrooms.FirstAsync();
        else room = Classroom.Create("101", null, null, null);
        if (db.Entry(room).State == EntityState.Detached) db.Classrooms.Add(room);
        var device = Domain.Equipment.Equipment.Create("Вымышленный принтер", null, null, EquipmentType.Printer, null, null, null, null, room.Id, null, EquipmentStatus.Active, null);
        db.Equipment.Add(device); await db.SaveChangesAsync(); return device;
    }
    private static async Task<HttpClient> Browser(AuthenticationTestDatabase database, TestAccount account)
    { var client = database.Factory.CreateBrowser(); (await LoginAsync(client, account)).EnsureSuccessStatusCode(); return client; }
    private static async Task<WorkTaskDetail> Create(HttpClient client, CreateWorkTaskRequest input)
    { using var response = await Send(client, HttpMethod.Post, "/api/work-tasks", input); Assert.Equal(HttpStatusCode.Created, response.StatusCode); return (await response.Content.ReadFromJsonAsync<WorkTaskDetail>())!; }
    private static async Task<HttpResponseMessage> Send(HttpClient client, HttpMethod method, string path, object? body = null, TestCsrfToken? csrf = null, bool fresh = true)
    {
        using var request = new HttpRequestMessage(method, path); if (body is not null) request.Content = JsonContent.Create(body);
        if (fresh) csrf ??= await GetCsrfAsync(client); if (csrf is not null) request.Headers.Add(csrf.HeaderName, csrf.RequestToken);
        return await client.SendAsync(request);
    }
}
