using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SchoolCRM.Application.Authentication;
using SchoolCRM.Application.Tickets;
using SchoolCRM.Domain.Tickets;
using SchoolCRM.Infrastructure.Identity;
using SchoolCRM.Infrastructure.Persistence;
using SchoolCRM.Infrastructure.Tickets;
using Xunit;
using static SchoolCRM.IntegrationTests.AuthenticationTestClient;

namespace SchoolCRM.IntegrationTests;

public sealed class TicketProcessingEndpointTests
{
    private static readonly CreateTicketRequest Input = new("Принтер", "Проверка <script>text</script>\nОписание", "PrintersScanners", null, null);
    [PostgreSqlTheory]
    [InlineData(null,401,false)] [InlineData("Manager",403,false)] [InlineData("Teacher",200,false)]
    [InlineData("Teacher,Manager",200,false)] [InlineData("Admin",200,true)] [InlineData("Admin,Teacher",200,true)]
    public async Task ReadsFilterOwnershipBeforeCountAndDetailProjection(string? roles, int status, bool all)
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var owner = await database.CreateUserAsync(AppRoles.Teacher); using var ownerClient = await Browser(database, owner);
        var own = await Create(ownerClient); var otherAccount = await database.CreateUserAsync(AppRoles.Teacher);
        using var other = await Browser(database, otherAccount); var foreign = await Create(other);
        using var client = database.Factory.CreateBrowser(); TestAccount? account = null;
        if (roles is not null)
        {
            account = roles.Contains("Teacher") && !all ? owner : await database.CreateUserAsync(roles.Split(','));
            if (roles == "Teacher,Manager")
            {
                await using var scope = database.Factory.Services.CreateAsyncScope();
                var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
                Assert.True((await users.AddToRoleAsync((await users.FindByIdAsync(owner.Id.ToString()))!, AppRoles.Manager)).Succeeded);
            }
            (await LoginAsync(client, account)).EnsureSuccessStatusCode();
        }
        using var response = await client.GetAsync("/api/tickets?pageSize=1"); Assert.Equal(status, (int)response.StatusCode); Assert.True(response.Headers.CacheControl?.NoStore);
        if (status == 200)
        {
            var page = (await response.Content.ReadFromJsonAsync<TicketPage>())!; Assert.Equal(all ? 2 : 1, page.TotalCount); Assert.Single(page.Items);
            if (!all) Assert.Equal(owner.Id, page.Items[0].Author.Id);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/tickets/{own.Id}")).StatusCode);
            Assert.Equal(all ? HttpStatusCode.OK : HttpStatusCode.NotFound, (await client.GetAsync($"/api/tickets/{foreign.Id}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/tickets/{Guid.NewGuid()}")).StatusCode);
            Assert.Equal(all ? HttpStatusCode.OK : HttpStatusCode.Forbidden, (await client.GetAsync("/api/tickets/assignees")).StatusCode);
            var json = await (await client.GetAsync($"/api/tickets/{own.Id}")).Content.ReadAsStringAsync();
            foreach (var secret in new[] { "passwordHash", "securityStamp", "concurrencyStamp", "email", "userName", "phoneNumber" }) Assert.DoesNotContain(secret, json);
        }
        else foreach (var path in new[] { $"/api/tickets/{own.Id}", "/api/tickets/assignees" })
            Assert.Equal(status, (int)(await client.GetAsync(path)).StatusCode);
    }

    [PostgreSqlFact]
    public async Task ServerSearchLiteralsFiltersPagesOrderingAndProjectionUseBoundedSql()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); var teacher = await database.CreateUserAsync(AppRoles.Teacher);
        using var client = await Browser(database, teacher); using var admin = await Browser(database, await database.CreateUserAsync(AppRoles.Admin));
        var roomId = Guid.NewGuid();
        await using (var scope = database.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Classrooms.Add(SchoolCRM.Domain.Classrooms.Classroom.Create("TEST-42", null, null, null)); await db.SaveChangesAsync(); roomId = (await db.Classrooms.SingleAsync()).Id;
        }
        var titles = new[] { "ПРИНТЕР 100%", "принтер _", "Путь \\ принтер", "Обычный принтер", "компьютер", "100x", "ПРИНТЕР 100%" };
        var created = new List<TicketCreatedResponse>();
        for (var i = 0; i < titles.Length; i++) created.Add(await Create(client, Input with { Title = titles[i], ClassroomId = i % 2 == 0 ? roomId : null, Category = i == 4 ? "Computers" : "PrintersScanners" }));
        await using (var scope = database.Factory.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.ExecuteSqlRawAsync("UPDATE \"Tickets\" SET \"CreatedAt\" = '2026-10-24T00:00:00Z'");
        foreach (var (term, expected) in new[] { ("принтер",5), ("%",2), ("_",1), ("\\",1), (created[0].Number.ToLowerInvariant(),1), ("' OR 1=1 --",0) })
        {
            var result = await admin.GetFromJsonAsync<TicketPage>("/api/tickets?search=" + Uri.EscapeDataString(term)); Assert.Equal(expected, result!.TotalCount);
        }
        var detail = await Detail(admin, created[0].Id); (await Put(admin, detail.Id, "status", new { Status = "Waiting", detail.Version })).EnsureSuccessStatusCode();
        var filtered = await admin.GetFromJsonAsync<TicketPage>($"/api/tickets?search=%25&status=Waiting&category=PrintersScanners&classroomId={roomId}&pageSize=1");
        Assert.Equal(1, filtered!.TotalCount); Assert.Equal(detail.Id, Assert.Single(filtered.Items).Id);
        Assert.Equal(0, (await admin.GetFromJsonAsync<TicketPage>($"/api/tickets?classroomId={Guid.NewGuid()}"))!.TotalCount);
        var allIds = new List<Guid>();
        for (var page = 1; page <= 4; page++)
        {
            var part = (await admin.GetFromJsonAsync<TicketPage>($"/api/tickets?page={page}&pageSize=2"))!;
            Assert.Equal(7, part.TotalCount); allIds.AddRange(part.Items.Select(t => t.Id));
        }
        await using var verifyScope = database.Factory.Services.CreateAsyncScope(); var verify = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var expectedOrder = await verify.Tickets.OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.Id).Select(t => t.Id).ToListAsync(); Assert.Equal(expectedOrder, allIds);
        var commands = new Commands();
        await using var instrumented = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(database.ConnectionString).AddInterceptors(commands).Options);
        var service = new TicketService(instrumented);
        await service.ListAsync(teacher.Id, false, new(PageSize: 1, Search: "%"), default);
        Assert.Equal(2, commands.Sql.Count); var sql = commands.Sql[1];
        Assert.Contains("ILIKE", sql); Assert.Contains("ESCAPE", sql); Assert.Contains("LIMIT", sql); Assert.Contains("OFFSET", sql); Assert.Contains("DESC", sql); Assert.Contains("JOIN", sql);
        Assert.DoesNotContain("Description", sql); Assert.DoesNotContain("PasswordHash", sql); Assert.DoesNotContain("SecurityStamp", sql);
        commands.Sql.Clear(); await service.ListAsync(teacher.Id, false, new(PageSize: 100), default); Assert.Equal(2, commands.Sql.Count);
    }

    [PostgreSqlFact]
    public async Task ValidationIncludesMalformedQueryUuidJsonEnumsVersionsAndAllowlist()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); using var admin = await Browser(database, await database.CreateUserAsync(AppRoles.Admin, AppRoles.Teacher)); var ticket = await Create(admin);
        foreach (var query in new[] { "page=0", "page=-1", "page=1000001", "page=abc", "pageSize=0", "pageSize=101", "pageSize=2147483648", "status=new", "status=0", "category=1", "category=other", "classroomId=bad", "classroomId=" + Guid.Empty, "search=%00", "search=" + new string('x',201) })
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync("/api/tickets?" + query)).StatusCode);
        foreach (var id in new[] { "bad", Guid.Empty.ToString() }) Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync($"/api/tickets/{id}")).StatusCode);
        foreach (var path in new[] { "status", "priority", "assignee" })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await Put(admin, ticket.Id, path, new { })).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await Put(admin, Guid.NewGuid(), path, Body(path, 1))).StatusCode);
        }
        var detail = await Detail(admin, ticket.Id);
        foreach (var value in new object?[] { null, "", "new", "0", 0, "Unknown", "New " })
            Assert.Equal(HttpStatusCode.BadRequest, (await Put(admin, ticket.Id, "status", new { Status = value, detail.Version })).StatusCode);
        foreach (var value in new object?[] { null, "", "normal", "1", 1, "Unknown", "Normal " })
            Assert.Equal(HttpStatusCode.BadRequest, (await Put(admin, ticket.Id, "priority", new { Priority = value, detail.Version })).StatusCode);
        foreach (var id in new[] { "bad", Guid.Empty.ToString() }) Assert.Equal(HttpStatusCode.BadRequest, (await Put(admin, ticket.Id, "assignee", new { AssignedToId = id, detail.Version })).StatusCode);
        Assert.Equal(detail, await Detail(admin, ticket.Id));
        using var success = await Put(admin, ticket.Id, "priority", new { Priority = "High", detail.Version, Title = "spoof", Description = "spoof", Number = "IT-999999", CreatedById = Guid.NewGuid(), Status = "Closed", AssignedToId = Guid.NewGuid() });
        Assert.Equal(HttpStatusCode.OK, success.StatusCode); var after = (await success.Content.ReadFromJsonAsync<TicketResponse>())!;
        Assert.Equal(detail.Title, after.Title); Assert.Equal(detail.Description, after.Description); Assert.Equal(detail.Number, after.Number); Assert.Equal(detail.Author, after.Author);
        Assert.Equal(detail.Status, after.Status); Assert.Null(after.Assignee); Assert.Equal("High", after.Priority);
    }

    [PostgreSqlTheory]
    [InlineData(null,401)] [InlineData("Teacher",403)] [InlineData("Manager",403)] [InlineData("Teacher,Manager",403)] [InlineData("Admin",200)] [InlineData("Admin,Teacher",200)]
    public async Task EveryMutationRequiresAdminIncludingTeachersOwnTickets(string? roles, int expected)
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); var owner = await database.CreateUserAsync(AppRoles.Teacher); using var teacher = await Browser(database, owner); var ticket = await Create(teacher);
        using var client = database.Factory.CreateBrowser();
        if (roles is not null) (await LoginAsync(client, roles == "Teacher" ? owner : await database.CreateUserAsync(roles.Split(',')))).EnsureSuccessStatusCode();
        using var admin = await Browser(database, await database.CreateUserAsync(AppRoles.Admin));
        foreach (var path in new[] { "status", "priority", "assignee" })
        {
            var before = await Detail(admin, ticket.Id);
            using var response = await Put(client, ticket.Id, path, Body(path, before.Version)); Assert.Equal(expected, (int)response.StatusCode); Assert.True(response.Headers.CacheControl?.NoStore);
            if (expected != 200) Assert.Equal(before, await Detail(admin, ticket.Id));
        }
    }

    [PostgreSqlFact]
    public async Task EveryMutationRequiresFreshIdentityBoundCsrfAndDoesNotChangeTicketOnFailure()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); using var admin = await Browser(database, await database.CreateUserAsync(AppRoles.Admin, AppRoles.Teacher));
        using var other = await Browser(database, await database.CreateUserAsync(AppRoles.Admin)); using var anonymous = database.Factory.CreateBrowser();
        var ticket = await Create(admin); var before = await Detail(admin, ticket.Id);
        foreach (var path in new[] { "status", "priority", "assignee" })
        foreach (var suffix in new[] { "", "/" })
        foreach (var csrf in new TestCsrfToken?[] { null, new("invalid","X-CSRF-TOKEN"), await GetCsrfAsync(other), await GetCsrfAsync(anonymous) })
        {
            using var response = await Send(admin, HttpMethod.Put, $"/api/tickets/{ticket.Id}/{path}{suffix}", Body(path, before.Version), csrf, false);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
        Assert.Equal(before, await Detail(admin, ticket.Id));
    }

    [PostgreSqlTheory]
    [InlineData("disabled")] [InlineData("revoked")] [InlineData("password")]
    public async Task SessionGuardsCoverReadsCandidatesAndAllMutations(string kind)
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); var account = await database.CreateUserAsync(AppRoles.Admin, AppRoles.Teacher); using var client = await Browser(database, account);
        var ticket = await Create(client); var detail = await Detail(client, ticket.Id); var csrf = await GetCsrfAsync(client);
        await using (var scope = database.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>(); var user = await db.Users.SingleAsync(u => u.Id == account.Id);
            if (kind == "disabled") user.IsActive = false;
            else if (kind == "revoked") user.SecurityStamp = Guid.NewGuid().ToString();
            else user.MustChangePassword = true;
            await db.SaveChangesAsync();
        }
        foreach (var path in new[] { "/api/tickets", $"/api/tickets/{ticket.Id}", "/api/tickets/assignees" })
        {
            var response = await client.GetAsync(path); Assert.Equal(kind == "password" ? 403 : 401, (int)response.StatusCode);
            if (kind == "password") Assert.Contains("password_change_required", await response.Content.ReadAsStringAsync());
        }
        foreach (var path in new[] { "status", "priority", "assignee" })
            Assert.Equal(kind == "password" ? 403 : 401, (int)(await Send(client, HttpMethod.Put, $"/api/tickets/{ticket.Id}/{path}", Body(path, detail.Version), csrf, false)).StatusCode);
    }

    [PostgreSqlFact]
    public async Task TimestampsNoopsAndStaleVersionsAreConsistentWithPersistedUtcData()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); using var admin = await Browser(database, await database.CreateUserAsync(AppRoles.Admin, AppRoles.Teacher)); var created = await Create(admin); var current = await Detail(admin, created.Id);
        foreach (var path in new[] { "status", "priority", "assignee" })
        {
            var body = path == "status" ? (object)new { Status = "New", current.Version } : path == "priority" ? new { Priority = "Normal", current.Version } : new { AssignedToId = (Guid?)null, current.Version };
            Assert.Equal(current, await ReadUpdate(await Put(admin, current.Id, path, body)));
        }
        foreach (var status in new[] { "Resolved", "Closed", "Resolved", "Waiting", "Closed", "New", "InProgress" })
        {
            var before = current; current = await ReadUpdate(await Put(admin, current.Id, "status", new { Status = status, current.Version }));
            Assert.NotEqual(before.Version, current.Version); Assert.NotNull(current.UpdatedAt); Assert.Equal(DateTimeKind.Utc, current.UpdatedAt.Value.Kind);
            Assert.Equal(before.CreatedAt, current.CreatedAt); Assert.Equal(before.Number, current.Number); Assert.Equal(before.Author, current.Author);
            if (status == "Resolved") { Assert.NotNull(current.ResolvedAt); Assert.Null(current.ClosedAt); }
            else if (status == "Closed") { Assert.NotNull(current.ClosedAt); Assert.Equal(before.ResolvedAt, current.ResolvedAt); }
            else { Assert.Null(current.ResolvedAt); Assert.Null(current.ClosedAt); }
            Assert.Equal(current, await ReadUpdate(await Put(admin, current.Id, "status", new { Status = status, current.Version })));
            using var stale = await Put(admin, current.Id, "priority", new { Priority = "Critical", Version = before.Version }); Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode); Assert.Contains("ticket_version_conflict", await stale.Content.ReadAsStringAsync());
            Assert.Equal(current, await Detail(admin, current.Id));
        }
    }

    [PostgreSqlFact]
    public async Task AssignmentEligibilityCandidatesAndExistingDisabledAssigneeRemainSafe()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); var adminAccount = await database.CreateUserAsync(AppRoles.Admin, AppRoles.Teacher); using var admin = await Browser(database, adminAccount); var ticket = await Create(admin);
        var teacher = await database.CreateUserAsync(AppRoles.Teacher); var manager = await database.CreateUserAsync(AppRoles.Manager); var disabled = await database.CreateUserAsync(AppRoles.Admin); var combined = await database.CreateUserAsync(AppRoles.Admin, AppRoles.Manager);
        await using (var scope = database.Factory.Services.CreateAsyncScope()) { var db = scope.ServiceProvider.GetRequiredService<AppDbContext>(); (await db.Users.SingleAsync(u => u.Id == disabled.Id)).IsActive = false; await db.SaveChangesAsync(); }
        var candidates = (await admin.GetFromJsonAsync<TicketAssigneePage>("/api/tickets/assignees?pageSize=100"))!;
        Assert.Equal(new[] { adminAccount.Id, combined.Id }.Order(), candidates.Items.Select(p => p.Id).Order());
        Assert.Equal(0, (await admin.GetFromJsonAsync<TicketAssigneePage>("/api/tickets/assignees?search=no-match"))!.TotalCount);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync("/api/tickets/assignees?pageSize=101")).StatusCode);
        var current = await Detail(admin, ticket.Id);
        foreach (var id in new[] { teacher.Id, manager.Id, disabled.Id, Guid.NewGuid() })
        { Assert.Equal(HttpStatusCode.Conflict, (await Put(admin, ticket.Id, "assignee", new { AssignedToId = id, current.Version })).StatusCode); Assert.Equal(current, await Detail(admin, ticket.Id)); }
        current = await ReadUpdate(await Put(admin, ticket.Id, "assignee", new { AssignedToId = combined.Id, current.Version })); Assert.Equal(combined.Id, current.Assignee!.Id);
        Assert.Equal(current, await ReadUpdate(await Put(admin, ticket.Id, "assignee", new { AssignedToId = combined.Id, current.Version })));
        await using (var scope = database.Factory.Services.CreateAsyncScope()) { var db = scope.ServiceProvider.GetRequiredService<AppDbContext>(); (await db.Users.SingleAsync(u => u.Id == combined.Id)).IsActive = false; await db.SaveChangesAsync(); }
        Assert.Equal(combined.Id, (await Detail(admin, ticket.Id)).Assignee!.Id);
        current = await ReadUpdate(await Put(admin, ticket.Id, "assignee", new { AssignedToId = adminAccount.Id, current.Version })); Assert.Equal(adminAccount.Id, current.Assignee!.Id);
        current = await ReadUpdate(await Put(admin, ticket.Id, "assignee", new { AssignedToId = (Guid?)null, current.Version })); Assert.Null(current.Assignee);
    }

    [PostgreSqlFact]
    public async Task TrueEfConcurrentWritesAndNoopRaceReturnConflictWithoutLostFields()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); using var admin = await Browser(database, await database.CreateUserAsync(AppRoles.Admin, AppRoles.Teacher)); var ticket = await Create(admin); var before = await Detail(admin, ticket.Id);
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously); var entered = 0;
        var barrier = new BeforeSave(async _ => { if (Interlocked.Increment(ref entered) == 2) gate.TrySetResult(); await gate.Task.WaitAsync(TimeSpan.FromSeconds(10)); });
        await using var a = Context(database, barrier); await using var b = Context(database, barrier);
        var results = await Task.WhenAll(new TicketService(a).ChangeStatusAsync(ticket.Id, before.Author.Id, new("Waiting", before.Version), default), new TicketService(b).ChangePriorityAsync(ticket.Id, before.Author.Id, new("Critical", before.Version), default));
        Assert.Single(results, r => r.Error == TicketOperationError.Conflict); Assert.Single(results, r => r.Error is null);
        var current = await Detail(admin, ticket.Id); Assert.True((current.Status == "Waiting" && current.Priority == "Normal") || (current.Status == "New" && current.Priority == "Critical"));
        using var stale = await Put(admin, current.Id, "status", new { Status = current.Status, Version = before.Version }); Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        // Change the row after the no-op load but immediately before its locking version check.
        var interceptor = new BeforeNoop(async () => {
            await using var scope = database.Factory.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE \"Tickets\" SET \"Title\" = {"Changed externally"} WHERE \"Id\" = {ticket.Id}");
        });
        await using var noop = Context(database, interceptor);
        var noChange = await new TicketService(noop).ChangePriorityAsync(ticket.Id, before.Author.Id, new(current.Priority, current.Version), default); Assert.Equal(TicketOperationError.Conflict, noChange.Error);
        Assert.Equal("Changed externally", (await Detail(admin, ticket.Id)).Title);
    }

    [PostgreSqlTheory]
    [InlineData(false)] [InlineData(true)]
    public async Task AssignmentLocksSerializeDisableOrRoleRemovalAndRejectPriorChanges(bool removeRole)
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); using var admin = await Browser(database, await database.CreateUserAsync(AppRoles.Admin, AppRoles.Teacher)); var ticket = await Create(admin); var before = await Detail(admin, ticket.Id); var candidate = await database.CreateUserAsync(AppRoles.Admin);
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously); var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var assigning = Context(database, new BeforeSave(async _ => { ready.TrySetResult(); await release.Task.WaitAsync(TimeSpan.FromSeconds(10)); }));
        var assignment = new TicketService(assigning).AssignAsync(ticket.Id, before.Author.Id, new(candidate.Id, before.Version), default);
        await ready.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await using var scope = database.Factory.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var competing = removeRole ? db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM \"AspNetUserRoles\" WHERE \"UserId\" = {candidate.Id}")
            : db.Database.ExecuteSqlInterpolatedAsync($"UPDATE \"AspNetUsers\" SET \"IsActive\" = false WHERE \"Id\" = {candidate.Id}");
        try { Assert.NotSame(competing, await Task.WhenAny(competing, Task.Delay(150))); }
        finally { release.TrySetResult(); }
        Assert.Null((await assignment).Error); await competing;
        var current = await Detail(admin, ticket.Id); Assert.Equal(candidate.Id, current.Assignee!.Id);
        Assert.Equal(HttpStatusCode.Conflict, (await Put(admin, ticket.Id, "assignee", new { AssignedToId = candidate.Id, current.Version })).StatusCode);
        Assert.Equal(current, await Detail(admin, ticket.Id));
        var cleared = await ReadUpdate(await Put(admin, ticket.Id, "assignee", new { AssignedToId = (Guid?)null, current.Version })); Assert.Null(cleared.Assignee);
    }

    [PostgreSqlFact]
    public async Task UpgradeFromActualStage41IsAdditivePreservesSequenceAllDataAndRepeatModel()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); using var admin = await Browser(database, await database.CreateUserAsync(AppRoles.Admin, AppRoles.Teacher)); var ticket = await Create(admin);
        await using var scope = database.Factory.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.GetService<IMigrator>().MigrateAsync("20261024153519_Tickets");
        var before = await Snapshot(database.ConnectionString);
        await db.Database.MigrateAsync(); await db.Database.MigrateAsync(); Assert.Equal(before, await Snapshot(database.ConnectionString)); Assert.False(db.Database.HasPendingModelChanges());
        Assert.Equal(11, (await db.Database.GetAppliedMigrationsAsync()).Count());
        var version = db.Model.FindEntityType(typeof(Ticket))!.FindProperty("Version")!; Assert.True(version.IsConcurrencyToken); Assert.Equal("xmin", version.GetColumnName());
        var detail = await Detail(admin, ticket.Id); Assert.True(detail.Version > 0); Assert.Equal(ticket.Number, detail.Number);
        Assert.Equal("IT-000002", (await Create(admin)).Number);
        await using var connection = new NpgsqlConnection(database.ConnectionString); await connection.OpenAsync();
        await using var indices = new NpgsqlCommand("SELECT count(*)::int FROM pg_indexes WHERE tablename = 'Tickets' AND indexname IN ('IX_Tickets_CreatedById','IX_Tickets_CreatedAt_Id','IX_Tickets_CreatedById_CreatedAt_Id')", connection);
        Assert.Equal(3, await indices.ExecuteScalarAsync());
    }

    [PostgreSqlFact]
    public async Task ParallelHttpUpdatesHaveOneWinnerAndUnexpectedSaveFailureIsSafeAndAtomic()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        using var first = await Browser(database, await database.CreateUserAsync(AppRoles.Admin, AppRoles.Teacher));
        using var second = await Browser(database, await database.CreateUserAsync(AppRoles.Admin));
        var created = await Create(first); var current = await Detail(first, created.Id);
        var responses = await Task.WhenAll(Put(first, created.Id, "status", new { Status = "InProgress", current.Version }),
            Put(second, created.Id, "priority", new { Priority = "Critical", current.Version }));
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        foreach (var response in responses) response.Dispose();
        current = await Detail(first, created.Id);
        await using var scope = database.Factory.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        // Force an unrelated database failure; the whole write must roll back and the client sees no SQL.
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"Tickets\" ADD CONSTRAINT \"TestTicketUpdateFailure\" CHECK (\"Priority\" <> 'Low')");
        using var failed = await Put(first, created.Id, "priority", new { Priority = "Low", current.Version });
        Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode); var json = await failed.Content.ReadAsStringAsync();
        Assert.DoesNotContain("TestTicketUpdateFailure", json); Assert.DoesNotContain("UPDATE", json); Assert.DoesNotContain("stack", json);
        Assert.Equal(current, await Detail(first, created.Id));
        var next = await ReadUpdate(await Put(first, created.Id, "priority", new { Priority = "High", current.Version })); Assert.Equal("High", next.Priority);
    }

    [PostgreSqlFact]
    public async Task ProductionReadAndWorkflowRejectHttpEvenWithForgedForwardedScheme()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        await using var factory = new AuthenticationTestFactory(database.ConnectionString, "Production");
        using var http = factory.CreateBrowser(); http.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");
        foreach (var path in new[] { "/api/tickets", $"/api/tickets/{Guid.NewGuid()}", "/api/tickets/assignees" })
            Assert.Equal(HttpStatusCode.BadRequest, (await http.GetAsync(path)).StatusCode);
        foreach (var kind in new[] { "status", "priority", "assignee" })
            Assert.Equal(HttpStatusCode.BadRequest, (await Send(http, HttpMethod.Put, $"/api/tickets/{Guid.NewGuid()}/{kind}", Body(kind,1), fresh:false)).StatusCode);
        using var https = factory.CreateBrowser(https:true);
        (await LoginAsync(https, await database.CreateUserAsync(AppRoles.Admin, AppRoles.Teacher))).EnsureSuccessStatusCode();
        var created = await Create(https); var current = await Detail(https,created.Id);
        Assert.Equal(HttpStatusCode.OK, (await https.GetAsync("/api/tickets")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Put(https, created.Id, "status", new { Status = "Waiting", current.Version })).StatusCode);
    }

    private static AppDbContext Context(AuthenticationTestDatabase db, IInterceptor interceptor) => new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(db.ConnectionString).AddInterceptors(interceptor).Options);
    private sealed class BeforeSave(Func<AppDbContext, Task> action) : SaveChangesInterceptor
    {
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        { await action((AppDbContext)eventData.Context!); return result; }
    }
    private sealed class Commands : DbCommandInterceptor
    {
        public List<string> Sql { get; } = [];
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        { Sql.Add(command.CommandText); return ValueTask.FromResult(result); }
    }
    private sealed class BeforeNoop(Func<Task> action) : DbCommandInterceptor
    {
        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        { if (command.CommandText.Contains("FOR SHARE")) await action(); return result; }
    }
    private static async Task<string[]> Snapshot(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString); await connection.OpenAsync(); var values = new List<string>();
        foreach (var table in new[] { "AspNetUsers", "AspNetRoles", "AspNetUserRoles", "AspNetUserClaims", "AspNetRoleClaims", "AspNetUserLogins", "AspNetUserTokens", "Classrooms", "Equipment", "EquipmentMaintenanceRecords", "Tickets" })
        {
            await using var command = new NpgsqlCommand($"SELECT md5(coalesce(jsonb_agg(to_jsonb(t) ORDER BY to_jsonb(t)::text)::text, '[]')) FROM \"{table}\" t", connection);
            values.Add((string)(await command.ExecuteScalarAsync())!);
        }
        await using var sequence = new NpgsqlCommand("SELECT last_value::text || ':' || is_called::text FROM \"TicketNumbers\"", connection);
        values.Add((string)(await sequence.ExecuteScalarAsync())!);
        return values.ToArray();
    }
    private static object Body(string kind, uint version) => kind == "status" ? new { Status = "Waiting", Version = version } : kind == "priority" ? new { Priority = "High", Version = version } : (object)new { AssignedToId = (Guid?)null, Version = version };
    private static async Task<HttpClient> Browser(AuthenticationTestDatabase db, TestAccount account) { var client = db.Factory.CreateBrowser(); (await LoginAsync(client, account)).EnsureSuccessStatusCode(); return client; }
    private static async Task<TicketCreatedResponse> Create(HttpClient client, CreateTicketRequest? input = null) { using var response = await Send(client, HttpMethod.Post, "/api/tickets", input ?? Input); response.EnsureSuccessStatusCode(); return (await response.Content.ReadFromJsonAsync<TicketCreatedResponse>())!; }
    private static async Task<TicketResponse> Detail(HttpClient client, Guid id) => (await client.GetFromJsonAsync<TicketResponse>($"/api/tickets/{id}"))!;
    private static async Task<TicketResponse> ReadUpdate(HttpResponseMessage response) { using (response) { response.EnsureSuccessStatusCode(); return (await response.Content.ReadFromJsonAsync<TicketResponse>())!; } }
    private static Task<HttpResponseMessage> Put(HttpClient client, Guid id, string kind, object body) => Send(client, HttpMethod.Put, $"/api/tickets/{id}/{kind}", body);
    private static async Task<HttpResponseMessage> Send(HttpClient client, HttpMethod method, string path, object? body = null, TestCsrfToken? csrf = null, bool fresh = true)
    { using var request = new HttpRequestMessage(method, path); if (body is not null) request.Content = JsonContent.Create(body); if (method != HttpMethod.Get && fresh) csrf ??= await GetCsrfAsync(client); if (csrf is not null) request.Headers.Add(csrf.HeaderName, csrf.RequestToken); return await client.SendAsync(request); }
}
