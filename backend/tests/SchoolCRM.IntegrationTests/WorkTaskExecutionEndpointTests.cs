using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using SchoolCRM.Application.Authentication;
using SchoolCRM.Application.Tasks;
using SchoolCRM.Domain.Tasks;
using SchoolCRM.Infrastructure.Persistence;
using SchoolCRM.Infrastructure.Tasks;
using Xunit;
using static SchoolCRM.IntegrationTests.AuthenticationTestClient;
using Status = SchoolCRM.Domain.Tasks.TaskStatus;

namespace SchoolCRM.IntegrationTests;

public sealed class WorkTaskExecutionEndpointTests
{
    private static SchoolCalendar Calendar(TimeProvider? clock = null) => new(clock ?? TimeProvider.System, TimeZoneInfo.FindSystemTimeZoneById("Asia/Yekaterinburg"));
    private static AppDbContext Context(AuthenticationTestDatabase database, params IInterceptor[] interceptors)
        => new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(database.ConnectionString).AddInterceptors(interceptors).Options);

    [PostgreSqlFact]
    public async Task StatusEndpointEnforcesRoleAndAssignmentWithNoExistenceDisclosure()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var manager = await database.CreateUserAsync(AppRoles.Manager); var admin = await database.CreateUserAsync(AppRoles.Admin);
        var both = await database.CreateUserAsync(AppRoles.Manager, AppRoles.Admin);
        var task = await Seed(database, manager.Id, admin.Id); var self = await Seed(database, both.Id, both.Id);
        foreach (var (account, target, expected) in new (TestAccount?, WorkTaskDetail, HttpStatusCode)[] {
            (null, task, HttpStatusCode.Unauthorized), (manager, task, HttpStatusCode.Forbidden),
            (await database.CreateUserAsync(AppRoles.Teacher), task, HttpStatusCode.Forbidden),
            (await database.CreateUserAsync(AppRoles.Admin), task, HttpStatusCode.NotFound),
            (both, task, HttpStatusCode.NotFound), (both, self, HttpStatusCode.OK), (admin, task, HttpStatusCode.OK) })
        {
            using var client = account is null ? database.Factory.CreateBrowser() : await Browser(database, account);
            using var response = await Put(client, target.Id, new { status = "InProgress", target.Version });
            Assert.Equal(expected, response.StatusCode); Assert.True(response.Headers.CacheControl?.NoStore);
        }
        using var assigned = await Browser(database, admin);
        Assert.Equal(HttpStatusCode.NotFound, (await Put(assigned, Guid.NewGuid(), new { status = "InProgress", task.Version })).StatusCode);
        using var owner = await Browser(database, manager);
        var latest = (await owner.GetFromJsonAsync<WorkTaskDetail>($"/api/work-tasks/{task.Id}"))!;
        Assert.Equal("InProgress", latest.Status); Assert.True(latest.IsOverdue); Assert.Null(latest.CompletedAt);
    }

    [PostgreSqlTheory]
    [InlineData("disabled", 401)] [InlineData("revoked", 401)] [InlineData("password", 403)]
    public async Task CurrentSessionRestrictionsApplyToPut(string mode, int expected)
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); var actor = await database.CreateUserAsync(AppRoles.Manager, AppRoles.Admin);
        var task = await Seed(database, actor.Id, actor.Id); using var client = await Browser(database, actor); var csrf = await GetCsrfAsync(client);
        await using var db = Context(database); var user = await db.Users.SingleAsync(u => u.Id == actor.Id);
        if (mode == "disabled") user.IsActive = false;
        if (mode == "revoked") user.SecurityStamp = Guid.NewGuid().ToString();
        if (mode == "password") user.MustChangePassword = true;
        await db.SaveChangesAsync();
        using var response = await Put(client, task.Id, new { status = "Completed", task.Version }, csrf);
        Assert.Equal(expected, (int)response.StatusCode);
        if (mode == "password") Assert.Contains("password_change_required", await response.Content.ReadAsStringAsync());
        Assert.Equal(Status.New, (await db.WorkTasks.AsNoTracking().SingleAsync()).Status);
    }

    [PostgreSqlFact]
    public async Task CsrfStrictBodyAndValidationNeverChangeTheRecord()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); var actor = await database.CreateUserAsync(AppRoles.Admin);
        var task = await Seed(database, (await database.CreateUserAsync(AppRoles.Manager)).Id, actor.Id); using var client = await Browser(database, actor);
        var valid = new { status = "Completed", task.Version }; using var other = await Browser(database, await database.CreateUserAsync(AppRoles.Admin));
        foreach (var csrf in new TestCsrfToken?[] { null, new("invalid", "X-CSRF-TOKEN"), await GetCsrfAsync(other) })
            Assert.Equal(HttpStatusCode.BadRequest, (await Put(client, task.Id, valid, csrf, fresh: false)).StatusCode);
        foreach (var body in new object[] { new { status = "Cancelled", task.Version }, new { status = "completed", task.Version }, new { status = "Unknown", task.Version },
            new { status = "0", task.Version }, new { status = "", task.Version }, new { status = (string?)null, task.Version }, new { status = 3, task.Version },
            new { status = "Completed" }, new { status = "Completed", version = task.Version.ToString() }, new { status = "Completed", version = -1 }, new { status = "Completed", version = 4294967296L }, new { status = "Completed", version = (uint?)null },
            new { status = "Completed", task.Version, priority = "Critical" }, new { status = "Completed", task.Version, dueDate = "2020-01-01" },
            new { status = "Completed", task.Version, assignedToId = actor.Id }, new { status = "Completed", task.Version, completedAt = "2000-01-01" },
            new { status = "Completed", task.Version, updatedAt = "2000-01-01" }, new { status = "Completed", task.Version, actorId = actor.Id } })
            Assert.Equal(HttpStatusCode.BadRequest, (await Put(client, task.Id, body)).StatusCode);
        foreach (var id in new[] { "bad", Guid.Empty.ToString() })
            Assert.Equal(HttpStatusCode.BadRequest, (await Write(client, $"/api/work-tasks/{id}/status", valid)).StatusCode);
        using var malformed = new HttpRequestMessage(HttpMethod.Put, $"/api/work-tasks/{task.Id}/status") { Content = new StringContent("{", Encoding.UTF8, "application/json") };
        var token = await GetCsrfAsync(client); malformed.Headers.Add(token.HeaderName, token.RequestToken);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(malformed)).StatusCode);
        Assert.Equal(task, await client.GetFromJsonAsync<WorkTaskDetail>($"/api/work-tasks/{task.Id}"));
        Assert.Equal(HttpStatusCode.OK, (await Put(client, task.Id, valid)).StatusCode);
    }

    [PostgreSqlFact]
    public async Task EveryTransitionAndNoOpPreserveFieldsDatesAndXminCorrectly()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); var actor = await database.CreateUserAsync(AppRoles.Admin);
        var manager = await database.CreateUserAsync(AppRoles.Manager); using var client = await Browser(database, actor);
        foreach (var current in Enum.GetValues<Status>()) foreach (var next in Enum.GetValues<Status>())
        {
            var task = await Seed(database, manager.Id, actor.Id, current);
            var allowed = current switch { Status.New => next is Status.InProgress or Status.Blocked or Status.Completed,
                Status.InProgress => next is Status.Blocked or Status.Completed, Status.Blocked => next is Status.InProgress or Status.Completed, _ => false };
            var noop = current == next && next != Status.Cancelled;
            using var response = await Put(client, task.Id, new { status = next.ToString(), task.Version });
            Assert.Equal(next == Status.Cancelled ? HttpStatusCode.BadRequest : allowed || noop ? HttpStatusCode.OK : HttpStatusCode.Conflict, response.StatusCode);
            var after = (await client.GetFromJsonAsync<WorkTaskDetail>($"/api/work-tasks/{task.Id}"))!;
            Assert.Equal((task.CreatedAt, task.Priority, task.DueDate, task.AssignedTo, task.CreatedBy, task.Title, task.Description),
                (after.CreatedAt, after.Priority, after.DueDate, after.AssignedTo, after.CreatedBy, after.Title, after.Description));
            if (allowed)
            {
                Assert.NotEqual(task.Version, after.Version); Assert.NotNull(after.UpdatedAt); Assert.Equal(DateTimeKind.Utc, after.UpdatedAt.Value.Kind);
                Assert.Equal(next == Status.Completed ? after.UpdatedAt : null, after.CompletedAt);
                Assert.Equal(next != Status.Completed, after.IsOverdue);
                using var stale = await Put(client, task.Id, new { status = next.ToString(), task.Version });
                Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode); Assert.Contains("work_task_stale_version", await stale.Content.ReadAsStringAsync());
            }
            else Assert.Equal(task, after);
            if (response.StatusCode == HttpStatusCode.Conflict) Assert.Contains("work_task_invalid_transition", await response.Content.ReadAsStringAsync());
        }
    }

    [PostgreSqlFact]
    public async Task CompetingBrowserSessionsReceiveExactlyOneConfirmedCompletion()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var actor = await database.CreateUserAsync(AppRoles.Admin);
        var task = await Seed(database, (await database.CreateUserAsync(AppRoles.Manager)).Id, actor.Id);
        using var first = await Browser(database, actor);
        using var second = await Browser(database, actor);
        var body = new { status = "Completed", task.Version };
        var tokens = await Task.WhenAll(GetCsrfAsync(first), GetCsrfAsync(second));
        var replies = await Task.WhenAll(Put(first, task.Id, body, tokens[0]), Put(second, task.Id, body, tokens[1]));
        using var success = Assert.Single(replies, r => r.StatusCode == HttpStatusCode.OK);
        using var conflict = Assert.Single(replies, r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Contains("work_task_stale_version", await conflict.Content.ReadAsStringAsync());
        var value = (await success.Content.ReadFromJsonAsync<WorkTaskDetail>())!;
        Assert.NotNull(value.CompletedAt); Assert.NotEqual(task.Version, value.Version);
        Assert.Equal(value, await second.GetFromJsonAsync<WorkTaskDetail>($"/api/work-tasks/{task.Id}"));
    }

    [PostgreSqlFact]
    public async Task ConcurrentCompletionHasOneWinnerAndNoPartialOrLostUpdate()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); var actor = await database.CreateUserAsync(AppRoles.Manager, AppRoles.Admin);
        var task = await Seed(database, actor.Id, actor.Id); var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var losing = Context(database, new BeforeSave(async () => { ready.TrySetResult(); await release.Task.WaitAsync(TimeSpan.FromSeconds(15)); }));
        var clock = new MutableClock(DateTimeOffset.Parse("2026-11-02T05:00:00Z"));
        var loser = new WorkTaskService(losing, Calendar(clock)).ChangeStatusAsync(task.Id, actor.Id, new("Completed", task.Version), default);
        await ready.Task.WaitAsync(TimeSpan.FromSeconds(15));
        WorkTaskResult winner;
        try
        {
            await using var winning = Context(database); clock.Value = clock.Value.AddMinutes(1);
            winner = await new WorkTaskService(winning, Calendar(clock)).ChangeStatusAsync(task.Id, actor.Id, new("Completed", task.Version), default);
            Assert.Null(winner.Error);
        }
        finally { release.TrySetResult(); }
        Assert.Equal(WorkTaskError.StaleVersion, (await loser).Error);
        await using var verify = Context(database); var service = new WorkTaskService(verify, Calendar(clock));
        var actual = await service.GetAsync(task.Id, actor.Id, false, true, default);
        Assert.Equal(winner.Value, actual); Assert.Equal(clock.Value.UtcDateTime, actual!.CompletedAt);
        Assert.Equal(actual.UpdatedAt, actual.CompletedAt); Assert.False(actual.IsOverdue);
        Assert.Equal(WorkTaskError.StaleVersion, (await service.ChangeStatusAsync(task.Id, actor.Id, new("Completed", task.Version), default)).Error);
        Assert.Equal(actual, (await service.ChangeStatusAsync(task.Id, actor.Id, new("Completed", actual.Version), default)).Value);
    }

    [PostgreSqlFact]
    public async Task NoOpLocksAndRechecksVersionAgainstAnUpdateAfterItsInitialRead()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); var actor = await database.CreateUserAsync(AppRoles.Admin);
        var task = await Seed(database, (await database.CreateUserAsync(AppRoles.Manager)).Id, actor.Id);
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously); var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var noop = Context(database, new BeforeNoOp(async () => { ready.TrySetResult(); await release.Task.WaitAsync(TimeSpan.FromSeconds(15)); }));
        var result = new WorkTaskService(noop, Calendar()).ChangeStatusAsync(task.Id, actor.Id, new("New", task.Version), default);
        await ready.Task.WaitAsync(TimeSpan.FromSeconds(15));
        try { await using var update = Context(database); Assert.Null((await new WorkTaskService(update, Calendar()).ChangeStatusAsync(task.Id, actor.Id, new("InProgress", task.Version), default)).Error); }
        finally { release.TrySetResult(); }
        Assert.Equal(WorkTaskError.StaleVersion, (await result).Error);
    }

    [PostgreSqlFact]
    public async Task OverdueUsesSchoolDateAcrossMidnightWithoutChangingStoredData()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); var actor = await database.CreateUserAsync(AppRoles.Manager, AppRoles.Admin);
        var clock = new MutableClock(DateTimeOffset.Parse("2026-11-01T18:59:59Z"));
        await using var db = Context(database); var service = new WorkTaskService(db, Calendar(clock));
        foreach (var status in Enum.GetValues<Status>()) foreach (var offset in new[] { -1, 0, 1 })
        {
            var due = new DateOnly(2026, 11, 1).AddDays(offset); var task = await Seed(database, actor.Id, actor.Id, status, due: due);
            var first = (await service.GetAsync(task.Id, actor.Id, true, true, default))!;
            var active = status is Status.New or Status.InProgress or Status.Blocked;
            Assert.Equal(active && offset < 0, first.IsOverdue);
            clock.Value = DateTimeOffset.Parse("2026-11-01T19:00:00Z");
            var second = (await service.GetAsync(task.Id, actor.Id, true, true, default))!;
            Assert.Equal(active && offset <= 0, second.IsOverdue);
            Assert.Equal(first with { IsOverdue = second.IsOverdue }, second);
            clock.Value = DateTimeOffset.Parse("2026-11-01T18:59:59Z");
        }
        var before = await db.WorkTasks.AsNoTracking().Select(t => new { t.Id, Version = EF.Property<uint>(t, "Version"), t.UpdatedAt, t.Status }).ToListAsync();
        clock.Value = clock.Value.AddDays(1);
        var overdue = await service.ListAsync(actor.Id, new(Scope: "assigned", OverdueOnly: true), default);
        Assert.Equal(6, overdue.TotalCount); Assert.All(overdue.Items, t => Assert.True(t.IsOverdue));
        Assert.Equal(before, await db.WorkTasks.AsNoTracking().Select(t => new { t.Id, Version = EF.Property<uint>(t, "Version"), t.UpdatedAt, t.Status }).ToListAsync());
    }

    [PostgreSqlFact]
    public async Task CombinedFiltersOwnershipSqlUrgencyAndStablePages()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); var actor = await database.CreateUserAsync(AppRoles.Manager, AppRoles.Admin);
        var other = await database.CreateUserAsync(AppRoles.Manager, AppRoles.Admin);
        var yesterday = new DateOnly(2026, 11, 1); var today = yesterday.AddDays(1);
        var a = await Seed(database, actor.Id, actor.Id, due: yesterday, priority: TaskPriority.High);
        var b = await Seed(database, actor.Id, actor.Id, due: yesterday, priority: TaskPriority.Critical);
        var tie = await Seed(database, actor.Id, actor.Id, due: yesterday, priority: TaskPriority.High);
        var c = await Seed(database, actor.Id, actor.Id, Status.Blocked, today, TaskPriority.Low);
        var d = await Seed(database, actor.Id, actor.Id, due: today.AddDays(1), priority: TaskPriority.Critical);
        var e = await Seed(database, actor.Id, actor.Id, Status.Completed, yesterday.AddDays(-5), TaskPriority.Critical);
        var f = await Seed(database, actor.Id, actor.Id, Status.Cancelled, today, TaskPriority.High);
        await Seed(database, other.Id, other.Id, due: yesterday, priority: TaskPriority.High);
        await using var db = Context(database); await db.Database.ExecuteSqlRawAsync("UPDATE \"WorkTasks\" SET \"CreatedAt\" = '2026-10-01T00:00:00Z'");
        var expected = new[] { b.Id }.Concat(new[] { a.Id, tie.Id }.OrderDescending()).Concat(new[] { c.Id, d.Id, e.Id, f.Id }).ToArray();
        var commands = new Commands(); await using var measured = Context(database, commands);
        var service = new WorkTaskService(measured, Calendar(new MutableClock(DateTimeOffset.Parse("2026-11-01T19:00:00Z"))));
        foreach (var scope in new[] { "created", "assigned" })
        {
            var ids = new List<Guid>();
            for (var page = 1; page <= 4; page++)
            {
                commands.Sql.Clear(); var result = await service.ListAsync(actor.Id, new(page, 2, scope, Sort: "urgency"), default);
                Assert.Equal(7, result.TotalCount); ids.AddRange(result.Items.Select(t => t.Id)); Assert.Equal(2, commands.Sql.Count);
                Assert.Contains("CASE", commands.Sql[1]); Assert.Contains("LIMIT", commands.Sql[1]); Assert.DoesNotContain("Description", commands.Sql[1]); Assert.DoesNotContain("PasswordHash", commands.Sql[1]);
            }
            Assert.Equal(expected, ids);
            foreach (var priority in new string?[] { null, "High" }) foreach (var from in new string?[] { null, "2026-11-01" })
            foreach (var to in new string?[] { null, "2026-11-01" }) foreach (var only in new[] { false, true })
            {
                var all = new[] { a, b, tie, c, d, e, f }.Where(t => (priority is null || t.Priority == priority) &&
                    (from is null || t.DueDate >= yesterday) && (to is null || t.DueDate <= yesterday) && (!only || t.Status is "New" or "InProgress" or "Blocked" && t.DueDate < today)).Select(t => t.Id).Order().ToArray();
                var result = await service.ListAsync(actor.Id, new(Scope: scope, Priority: priority, DueFrom: from, DueTo: to, OverdueOnly: only), default);
                Assert.Equal(all, result.Items.Select(t => t.Id).Order()); Assert.Equal(all.Length, result.TotalCount);
            }
        }
        using var client = await Browser(database, actor);
        foreach (var query in new[] { "priority=0", "priority=high", "priority=", "dueFrom=2026-02-30", "dueFrom=2026-1-01", "dueFrom=", "dueTo=tomorrow", "dueFrom=2026-11-02&dueTo=2026-11-01", "overdueOnly=yes", "overdueOnly=1", "overdueOnly=", "sort=Urgency", "sort=", "sort=DROP%20TABLE", "page=0", "pageSize=101" })
            Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/work-tasks?" + query)).StatusCode);
    }

    [PostgreSqlFact]
    public async Task StorageFailureRollsBackStatusAndDoesNotExposeSql()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); var actor = await database.CreateUserAsync(AppRoles.Manager, AppRoles.Admin);
        var task = await Seed(database, actor.Id, actor.Id); await using var db = Context(database);
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"WorkTasks\" ADD CONSTRAINT \"TestExecutionFailure\" CHECK (\"Status\" <> 'Completed')");
        using var client = await Browser(database, actor); using var response = await Put(client, task.Id, new { status = "Completed", task.Version });
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode); var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("TestExecutionFailure", body); Assert.DoesNotContain("Npgsql", body); Assert.DoesNotContain("UPDATE", body);
        Assert.Equal(task, await client.GetFromJsonAsync<WorkTaskDetail>($"/api/work-tasks/{task.Id}"));
        Assert.False(db.Database.HasPendingModelChanges());
    }

    private static async Task<WorkTaskDetail> Seed(AuthenticationTestDatabase database, Guid author, Guid assignee, Status status = Status.New, DateOnly? due = null, TaskPriority priority = TaskPriority.High)
    {
        await using var db = Context(database); var task = WorkTask.Create("Вымышленное поручение", "Описание", author, assignee, priority, due ?? new(2026, 1, 1));
        db.WorkTasks.Add(task); if (status != Status.New) db.Entry(task).Property(t => t.Status).CurrentValue = status;
        if (status == Status.Completed) db.Entry(task).Property(t => t.CompletedAt).CurrentValue = DateTime.UtcNow;
        await db.SaveChangesAsync(); return (await new WorkTaskService(db, Calendar()).GetAsync(task.Id, assignee, false, true, default))!;
    }
    private static async Task<HttpClient> Browser(AuthenticationTestDatabase database, TestAccount account)
    { var client = database.Factory.CreateBrowser(); (await LoginAsync(client, account)).EnsureSuccessStatusCode(); return client; }
    private static Task<HttpResponseMessage> Put(HttpClient client, Guid id, object body, TestCsrfToken? csrf = null, bool fresh = true)
        => Write(client, $"/api/work-tasks/{id}/status", body, csrf, fresh);
    private static async Task<HttpResponseMessage> Write(HttpClient client, string path, object body, TestCsrfToken? csrf = null, bool fresh = true)
    {
        if (fresh) csrf ??= await GetCsrfAsync(client);
        using var request = new HttpRequestMessage(HttpMethod.Put, path) { Content = JsonContent.Create(body) };
        if (csrf is not null) request.Headers.Add(csrf.HeaderName, csrf.RequestToken);
        return await client.SendAsync(request);
    }
    private sealed class MutableClock(DateTimeOffset value) : TimeProvider { public DateTimeOffset Value { get; set; } = value; public override DateTimeOffset GetUtcNow() => Value; }
    private sealed class BeforeSave(Func<Task> action) : SaveChangesInterceptor
    {
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data, InterceptionResult<int> result, CancellationToken token = default) { await action(); return result; }
    }
    private sealed class BeforeNoOp(Func<Task> action) : DbCommandInterceptor
    {
        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData data, InterceptionResult<DbDataReader> result, CancellationToken token = default)
        { if (command.CommandText.Contains("FOR SHARE")) await action(); return result; }
    }
    private sealed class Commands : DbCommandInterceptor
    {
        public List<string> Sql { get; } = [];
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData data, InterceptionResult<DbDataReader> result, CancellationToken token = default)
        { Sql.Add(command.CommandText); return ValueTask.FromResult(result); }
    }
}
