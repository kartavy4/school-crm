using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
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

// Managed concurrency of the assignment control against a real PostgreSQL. Every scenario starts two
// overlapping operations, lets the first one keep the parent row lock until the test releases it and
// proves that the second one really waits for the lock instead of running after the first one.
public sealed class WorkTaskControlConcurrencyTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    private static SchoolCalendar Calendar(TimeProvider? clock = null)
        => new(clock ?? TimeProvider.System, TimeZoneInfo.FindSystemTimeZoneById("Asia/Yekaterinburg"));

    private static AppDbContext Context(AuthenticationTestDatabase database, params IInterceptor[] interceptors)
        => new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(database.ConnectionString).AddInterceptors(interceptors).Options);

    [PostgreSqlFact]
    public async Task CancellationAndCompletionRaceHasOneWinnerInBothOrders()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var manager = await database.CreateUserAsync(AppRoles.Manager);
        var admin = await database.CreateUserAsync(AppRoles.Admin);
        var clock = new MutableClock(DateTimeOffset.Parse("2026-11-14T05:00:00Z"));
        var start = clock.Value.UtcDateTime;

        // The cancellation locks the parent row first; the completion has to wait for that lock.
        var first = await Seed(database, manager.Id, admin.Id);
        var pause = new PauseSaveChanges(before: true);
        await using var cancelling = Context(database, pause);
        await using var completing = Context(database);
        Task<WorkTaskResult>? cancel = null;
        Task<WorkTaskResult>? complete = null;
        try
        {
            cancel = new WorkTaskService(cancelling, Calendar(clock)).CancelAsync(first.Id, manager.Id, new(first.Version), default);
            await pause.Ready.WaitAsync(Limit);
            clock.Value = clock.Value.AddMinutes(1);
            complete = new WorkTaskService(completing, Calendar(clock)).ChangeStatusAsync(first.Id, admin.Id,
                new("Completed", first.Version), default);
            await AssertBlockedAsync(database, "WorkTasks");
        }
        finally { pause.Release(); Observe(cancel); Observe(complete); }
        var cancelled = await cancel!;
        var completed = await complete!;

        Assert.Null(cancelled.Error);
        Assert.Equal(WorkTaskError.StaleVersion, completed.Error);
        Assert.Null(completed.Value);
        var state = await ReadState(database, first.Id);
        Assert.Equal(Status.Cancelled, state.Status);
        Assert.Equal(start, state.UpdatedAt);
        Assert.Null(state.CompletedAt);
        Assert.NotEqual(first.Version, state.Version);
        var events = await ReadHistory(database, first.Id);
        var terminal = Assert.Single(events);
        Assert.Equal(TaskHistoryEventType.Cancelled, terminal.EventType);
        Assert.Equal((Status?)Status.New, terminal.OldStatus);
        Assert.Equal((Status?)Status.Cancelled, terminal.NewStatus);
        Assert.Equal(start, terminal.CreatedAt);

        // The completion loses with the stale version of the assignment, exactly as the endpoint reports it.
        using var browser = await Browser(database, admin);
        using var stale = await SetStatus(browser, first.Id, "Completed", first.Version);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Contains("work_task_stale_version", await stale.Content.ReadAsStringAsync());

        // The completion locks the parent row first; the cancellation has to wait for that lock.
        var second = await Seed(database, manager.Id, admin.Id);
        var secondStart = start.AddMinutes(1);
        var holding = new PauseSaveChanges(before: false);
        await using var holdingContext = Context(database, holding);
        await using var waiting = Context(database);
        Task<WorkTaskResult>? completion = null;
        Task<WorkTaskResult>? cancellation = null;
        try
        {
            clock.Value = secondStart;
            completion = new WorkTaskService(holdingContext, Calendar(clock)).ChangeStatusAsync(second.Id, admin.Id,
                new("Completed", second.Version), default);
            await holding.Ready.WaitAsync(Limit);
            clock.Value = secondStart.AddMinutes(1);
            cancellation = new WorkTaskService(waiting, Calendar(clock)).CancelAsync(second.Id, manager.Id,
                new(second.Version), default);
            await AssertBlockedAsync(database, "WorkTasks");
        }
        finally { holding.Release(); Observe(completion); Observe(cancellation); }
        var finished = await completion!;
        var refused = await cancellation!;

        Assert.Null(finished.Error);
        Assert.Equal(WorkTaskError.StaleVersion, refused.Error);
        var done = await ReadState(database, second.Id);
        Assert.Equal(Status.Completed, done.Status);
        Assert.Equal(secondStart, done.UpdatedAt);
        Assert.Equal(secondStart, done.CompletedAt);
        Assert.NotEqual(second.Version, done.Version);
        var doneEvents = await ReadHistory(database, second.Id);
        var doneTerminal = Assert.Single(doneEvents);
        Assert.Equal(TaskHistoryEventType.Completed, doneTerminal.EventType);
        Assert.Equal((Status?)Status.New, doneTerminal.OldStatus);
        Assert.Equal((Status?)Status.Completed, doneTerminal.NewStatus);
    }

    [PostgreSqlFact]
    public async Task ReassignmentAndCommentRaceKeepsOnlyTheAllowedCommentInBothOrders()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var manager = await database.CreateUserAsync(AppRoles.Manager);
        var admin = await database.CreateUserAsync(AppRoles.Admin);
        var next = await database.CreateUserAsync(AppRoles.Admin);
        var clock = new MutableClock(DateTimeOffset.Parse("2026-11-14T06:00:00Z"));
        var start = clock.Value.UtcDateTime;

        // The reassignment locks the parent row first; the comment of the current assignee has to wait
        // for that lock and must fail the ownership check that follows it.
        var first = await Seed(database, manager.Id, admin.Id);
        var pause = new PauseSaveChanges(before: true);
        await using var reassigning = Context(database, pause);
        await using var commenting = Context(database);
        Task<WorkTaskResult>? reassign = null;
        Task<TaskCommentResult>? comment = null;
        try
        {
            reassign = new WorkTaskService(reassigning, Calendar(clock)).UpdateManagementAsync(first.Id, manager.Id,
                new("Normal", first.DueDate, next.Id, first.Version), default);
            await pause.Ready.WaitAsync(Limit);
            comment = new WorkTaskService(commenting, Calendar(clock)).AddCommentAsync(first.Id, admin.Id, false, true,
                new("Комментарий до переназначения"), default);
            await AssertBlockedAsync(database, "WorkTasks");
        }
        finally { pause.Release(); Observe(reassign); Observe(comment); }
        var reassigned = await reassign!;
        var late = await comment!;

        Assert.Null(reassigned.Error);
        Assert.Equal(WorkTaskError.NotFound, late.Error);
        Assert.Null(late.Value);
        Assert.Equal(0, await CountComments(database, first.Id));
        var state = await ReadState(database, first.Id);
        Assert.Equal(next.Id, state.AssignedToId);
        Assert.NotEqual(first.Version, state.Version);
        var events = await ReadHistory(database, first.Id);
        var changed = Assert.Single(events);
        Assert.Equal(TaskHistoryEventType.AssigneeChanged, changed.EventType);
        Assert.Equal(admin.Id, changed.OldAssigneeId);
        Assert.Equal(next.Id, changed.NewAssigneeId);
        Assert.Equal(start, changed.CreatedAt);

        // The previous assignee lost the access, so the same comment over HTTP is refused with 404.
        using var previous = await Browser(database, admin);
        using var refused = await AddComment(previous, first.Id, new { text = "Опоздавший комментарий" });
        Assert.Equal(HttpStatusCode.NotFound, refused.StatusCode);
        Assert.Equal(0, await CountComments(database, first.Id));

        // The comment takes the shared lock of the parent row first; the reassignment has to wait for it.
        var second = await Seed(database, manager.Id, admin.Id);
        var commentPause = new PauseSaveChanges(before: true);
        var reassignPause = new PauseSaveChanges(before: true);
        await using var commentContext = Context(database, commentPause);
        await using var reassignContext = Context(database, reassignPause);
        Task<TaskCommentResult>? allowed = null;
        Task<WorkTaskResult>? moved = null;
        try
        {
            allowed = new WorkTaskService(commentContext, Calendar(clock)).AddCommentAsync(second.Id, admin.Id, false, true,
                new("Комментарий до переназначения"), default);
            await commentPause.Ready.WaitAsync(Limit);
            moved = new WorkTaskService(reassignContext, Calendar(clock)).UpdateManagementAsync(second.Id, manager.Id,
                new("Normal", second.DueDate, next.Id, second.Version), default);
            await AssertBlockedAsync(database, "WorkTasks");
            commentPause.Release();
            var accepted = await allowed!;
            Assert.Null(accepted.Error);
            Assert.NotNull(accepted.Value);
            Assert.Equal("Комментарий до переназначения", accepted.Value!.Text);
            Assert.Equal(admin.Id, accepted.Value.Author.Id);
            await reassignPause.Ready.WaitAsync(Limit);
            // The comment is committed, but the parent row still carries the old version: only the
            // manager control may move it.
            var committed = await ReadState(database, second.Id);
            Assert.Equal(second.Version, committed.Version);
            Assert.Equal(admin.Id, committed.AssignedToId);
            Assert.Equal(1, await CountComments(database, second.Id));
        }
        finally { commentPause.Release(); reassignPause.Release(); Observe(allowed); Observe(moved); }
        var finished = await moved!;

        Assert.Null(finished.Error);
        var final = await ReadState(database, second.Id);
        Assert.Equal(next.Id, final.AssignedToId);
        Assert.NotEqual(second.Version, final.Version);
        Assert.Equal(1, await CountComments(database, second.Id));
        var finalEvents = await ReadHistory(database, second.Id);
        Assert.Single(finalEvents);
        Assert.Equal(TaskHistoryEventType.AssigneeChanged, finalEvents[0].EventType);

        // The accepted comment is a normal created comment of the endpoint.
        using var current = await Browser(database, next);
        using var created = await AddComment(current, second.Id, new { text = "Комментарий после переназначения" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(2, await CountComments(database, second.Id));
    }

    [PostgreSqlFact]
    public async Task ManagementAndExecutionWithTheSameVersionLeaveOneWinnerWithoutExtraEvents()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var manager = await database.CreateUserAsync(AppRoles.Manager);
        var admin = await database.CreateUserAsync(AppRoles.Admin);
        var clock = new MutableClock(DateTimeOffset.Parse("2026-11-14T07:00:00Z"));

        // The manager control locks the parent row first; the working status has to wait for it.
        var first = await Seed(database, manager.Id, admin.Id);
        var pause = new PauseSaveChanges(before: true);
        await using var managing = Context(database, pause);
        await using var executing = Context(database);
        Task<WorkTaskResult>? manage = null;
        Task<WorkTaskResult>? execute = null;
        try
        {
            manage = new WorkTaskService(managing, Calendar(clock)).UpdateManagementAsync(first.Id, manager.Id,
                new("Critical", first.DueDate, admin.Id, first.Version), default);
            await pause.Ready.WaitAsync(Limit);
            execute = new WorkTaskService(executing, Calendar(clock)).ChangeStatusAsync(first.Id, admin.Id,
                new("InProgress", first.Version), default);
            await AssertBlockedAsync(database, "WorkTasks");
        }
        finally { pause.Release(); Observe(manage); Observe(execute); }
        var managed = await manage!;
        var executed = await execute!;

        Assert.Null(managed.Error);
        Assert.Equal(WorkTaskError.StaleVersion, executed.Error);
        var state = await ReadState(database, first.Id);
        Assert.Equal(TaskPriority.Critical, state.Priority);
        Assert.Equal(Status.New, state.Status);
        var events = await ReadHistory(database, first.Id);
        var changed = Assert.Single(events);
        Assert.Equal(TaskHistoryEventType.PriorityChanged, changed.EventType);
        Assert.Equal(TaskPriority.Normal, changed.OldPriority);
        Assert.Equal(TaskPriority.Critical, changed.NewPriority);

        // The working status locks the parent row first; the manager control has to wait for it.
        var second = await Seed(database, manager.Id, admin.Id);
        var holding = new PauseSaveChanges(before: false);
        await using var holdingContext = Context(database, holding);
        await using var waiting = Context(database);
        Task<WorkTaskResult>? running = null;
        Task<WorkTaskResult>? control = null;
        try
        {
            running = new WorkTaskService(holdingContext, Calendar(clock)).ChangeStatusAsync(second.Id, admin.Id,
                new("InProgress", second.Version), default);
            await holding.Ready.WaitAsync(Limit);
            control = new WorkTaskService(waiting, Calendar(clock)).UpdateManagementAsync(second.Id, manager.Id,
                new("Critical", second.DueDate, admin.Id, second.Version), default);
            await AssertBlockedAsync(database, "WorkTasks");
        }
        finally { holding.Release(); Observe(running); Observe(control); }
        var progressed = await running!;
        var rejected = await control!;

        Assert.Null(progressed.Error);
        Assert.Equal(WorkTaskError.StaleVersion, rejected.Error);
        var after = await ReadState(database, second.Id);
        Assert.Equal(Status.InProgress, after.Status);
        Assert.Equal(TaskPriority.Normal, after.Priority);
        var afterEvents = await ReadHistory(database, second.Id);
        var status = Assert.Single(afterEvents);
        Assert.Equal(TaskHistoryEventType.StatusChanged, status.EventType);
        Assert.Equal((Status?)Status.New, status.OldStatus);
        Assert.Equal((Status?)Status.InProgress, status.NewStatus);
    }

    [PostgreSqlTheory]
    [InlineData("disabled")]
    [InlineData("membership")]
    public async Task CandidateDisabledOrRoleRemovedBeforeValidationIsRejectedWithoutPartialWrite(string mode)
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var manager = await database.CreateUserAsync(AppRoles.Manager);
        var admin = await database.CreateUserAsync(AppRoles.Admin);
        var candidate = await database.CreateUserAsync(AppRoles.Admin);
        var target = await Seed(database, manager.Id, admin.Id);

        // The fixture holds the user lock of the candidate and changes the candidate inside that
        // transaction, exactly like the concurrent user management does.
        await using var fixture = new NpgsqlConnection(database.ConnectionString);
        await fixture.OpenAsync();
        await using var locking = fixture.BeginTransaction();
        await using (var command = new NpgsqlCommand(
            "SELECT * FROM \"AspNetUsers\" WHERE \"Id\" = @id FOR UPDATE", fixture))
        {
            command.Parameters.AddWithValue("id", candidate.Id);
            await command.ExecuteNonQueryAsync();
        }
        if (mode == "disabled")
        {
            await using var command = new NpgsqlCommand(
                "UPDATE \"AspNetUsers\" SET \"IsActive\" = false WHERE \"Id\" = @id", fixture);
            command.Parameters.AddWithValue("id", candidate.Id);
            await command.ExecuteNonQueryAsync();
        }
        else
        {
            await using var command = new NpgsqlCommand(
                "DELETE FROM \"AspNetUserRoles\" WHERE \"UserId\" = @id AND \"RoleId\" = (SELECT \"Id\" FROM \"AspNetRoles\" WHERE \"Name\" = @role)",
                fixture);
            command.Parameters.AddWithValue("id", candidate.Id);
            command.Parameters.AddWithValue("role", AppRoles.Admin);
            await command.ExecuteNonQueryAsync();
        }

        var signal = new SignalReader(text => text.Contains("\"AspNetUsers\"", StringComparison.Ordinal) && text.Contains("FOR UPDATE", StringComparison.Ordinal));
        await using var managing = Context(database, signal);
        Task<WorkTaskResult>? manage = null;
        try
        {
            manage = new WorkTaskService(managing, Calendar()).UpdateManagementAsync(target.Id, manager.Id,
                new("Critical", target.DueDate, candidate.Id, target.Version), default);
            await signal.Ready.WaitAsync(Limit);
            await AssertBlockedAsync(database, "AspNetUsers");
            // The manager control owns the parent row while it waits for the user lock.
            await using var probe = new NpgsqlConnection(database.ConnectionString);
            await probe.OpenAsync();
            await using var parent = new NpgsqlCommand(
                "SELECT 1 FROM \"WorkTasks\" WHERE \"Id\" = @id FOR UPDATE NOWAIT", probe);
            parent.Parameters.AddWithValue("id", target.Id);
            var blocked = await Assert.ThrowsAsync<PostgresException>(() => parent.ExecuteNonQueryAsync());
            Assert.Equal(PostgresErrorCodes.LockNotAvailable, blocked.SqlState);
        }
        finally { Observe(manage); }
        await locking.CommitAsync();
        var result = await manage!;

        Assert.Equal(WorkTaskError.InvalidAssignee, result.Error);
        Assert.Null(result.Value);
        var state = await ReadState(database, target.Id);
        Assert.Equal(TaskPriority.Normal, state.Priority);
        Assert.Equal(admin.Id, state.AssignedToId);
        Assert.Equal(target.DueDate, state.DueDate);
        Assert.Equal(target.Version, state.Version);
        Assert.Null(state.UpdatedAt);
        Assert.Empty(await ReadHistory(database, target.Id));

        // The endpoint reports the same refusal and the assignment stays untouched.
        using var browser = await Browser(database, manager);
        using var refused = await SetManagement(browser, target.Id, new
        { priority = "Critical", dueDate = target.DueDate.ToString("yyyy-MM-dd"), assignedToId = candidate.Id, version = target.Version });
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Contains("work_task_invalid_assignee", await refused.Content.ReadAsStringAsync());
        var unchanged = await ReadState(database, target.Id);
        Assert.Equal(target.Version, unchanged.Version);
        Assert.Equal(admin.Id, unchanged.AssignedToId);
        Assert.Empty(await ReadHistory(database, target.Id));
    }

    // The parent row is written first and the history event afterwards in one transaction. A failure of
    // the history insert must roll the whole change back and must not be masked as a business conflict.
    [PostgreSqlTheory]
    [InlineData("status")]
    [InlineData("management")]
    public async Task FailedHistoryInsertRollsBackTheParentWriteAndKeepsTheSafeServerError(string mode)
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var manager = await database.CreateUserAsync(AppRoles.Manager);
        var admin = await database.CreateUserAsync(AppRoles.Admin);
        var next = await database.CreateUserAsync(AppRoles.Admin);
        var target = await Seed(database, manager.Id, admin.Id);
        await using (var db = Context(database))
            await db.Database.ExecuteSqlRawAsync(mode == "status"
                ? "ALTER TABLE \"TaskHistoryEntries\" ADD CONSTRAINT \"TestHistoryFailure\" CHECK (\"EventType\" <> 'Completed')"
                : "ALTER TABLE \"TaskHistoryEntries\" ADD CONSTRAINT \"TestHistoryFailure\" CHECK (\"EventType\" <> 'AssigneeChanged')");
        var before = await ReadState(database, target.Id);
        Assert.Empty(await ReadHistory(database, target.Id));

        using var browser = await Browser(database, mode == "status" ? admin : manager);
        using var response = mode == "status"
            ? await SetStatus(browser, target.Id, "Completed", target.Version)
            : await SetManagement(browser, target.Id, new
            {
                priority = "Critical", dueDate = target.DueDate.ToString("yyyy-MM-dd"),
                assignedToId = next.Id, version = target.Version
            });

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("TestHistoryFailure", body);
        Assert.DoesNotContain("TaskHistoryEntries", body);
        Assert.DoesNotContain("Npgsql", body);
        Assert.DoesNotContain("Postgres", body);
        Assert.DoesNotContain("INSERT", body);

        // The parent row keeps every field and its row version, and no event was written.
        var after = await ReadState(database, target.Id);
        Assert.Equal(before.Status, after.Status);
        Assert.Equal(before.Version, after.Version);
        Assert.Equal(before.UpdatedAt, after.UpdatedAt);
        Assert.Equal(before.CompletedAt, after.CompletedAt);
        Assert.Equal(before.Priority, after.Priority);
        Assert.Equal(before.DueDate, after.DueDate);
        Assert.Equal(before.AssignedToId, after.AssignedToId);
        Assert.Equal(before.Title, after.Title);
        Assert.Empty(await ReadHistory(database, target.Id));
    }

    // Waits until a second backend of this isolated database really waits for a lock and proves that
    // the wait belongs to the expected row instead of a random delay.
    private static async Task AssertBlockedAsync(AuthenticationTestDatabase database, string expected)
    {
        var deadline = DateTime.UtcNow + Limit;
        while (DateTime.UtcNow < deadline)
        {
            await using var connection = new NpgsqlConnection(database.ConnectionString);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(
                """
                SELECT (SELECT count(*)::int FROM pg_stat_activity a
                        WHERE a.datname = current_database() AND a.pid <> pg_backend_pid()
                          AND a.wait_event_type = 'Lock'),
                       coalesce((SELECT string_agg(a.query, ' | ') FROM pg_stat_activity a
                                  WHERE a.datname = current_database() AND a.pid <> pg_backend_pid()
                                    AND a.wait_event_type = 'Lock'), '')
                """, connection);
            await using var reader = await command.ExecuteReaderAsync();
            await reader.ReadAsync();
            var waiting = reader.GetInt32(0);
            var blocked = reader.GetString(1);
            if (waiting > 0)
            {
                Assert.True(blocked.Length == 0 || blocked.Contains(expected, StringComparison.Ordinal),
                    $"Ожидалась блокировка строки {expected}, а не: {blocked}");
                return;
            }
            await Task.Delay(100);
        }
        Assert.Fail("Второй запрос не дождался блокировки строки поручения.");
    }

    private static async Task<WorkTaskDetail> Seed(AuthenticationTestDatabase database, Guid author, Guid assignee,
        Status status = Status.New, DateOnly? due = null, TaskPriority priority = TaskPriority.Normal)
    {
        await using var db = Context(database);
        var task = WorkTask.Create("Вымышленное поручение", "Описание", author, assignee, priority,
            due ?? new DateOnly(2026, 12, 1));
        db.WorkTasks.Add(task);
        if (status != Status.New) db.Entry(task).Property(t => t.Status).CurrentValue = status;
        await db.SaveChangesAsync();
        return (await new WorkTaskService(db, Calendar()).GetAsync(task.Id, assignee, false, true, default))!;
    }

    private static async Task<TaskState> ReadState(AuthenticationTestDatabase database, Guid id)
    {
        await using var db = Context(database);
        return await db.WorkTasks.AsNoTracking().Where(t => t.Id == id)
            .Select(t => new TaskState(t.Status, t.UpdatedAt, t.CompletedAt, EF.Property<uint>(t, "Version"),
                t.AssignedToId, t.Priority, t.DueDate, t.Title)).SingleAsync();
    }

    private static async Task<List<TaskHistoryEntry>> ReadHistory(AuthenticationTestDatabase database, Guid id)
    {
        await using var db = Context(database);
        return await db.TaskHistoryEntries.AsNoTracking().Where(h => h.TaskId == id).ToListAsync();
    }

    private static async Task<int> CountComments(AuthenticationTestDatabase database, Guid id)
    {
        await using var db = Context(database);
        return await db.TaskComments.AsNoTracking().CountAsync(c => c.TaskId == id);
    }

    private static async Task<HttpClient> Browser(AuthenticationTestDatabase database, TestAccount account)
    {
        var client = database.Factory.CreateBrowser();
        (await LoginAsync(client, account)).EnsureSuccessStatusCode();
        return client;
    }

    private static async Task<HttpResponseMessage> SetStatus(HttpClient client, Guid id, string status, uint version)
        => await Write(HttpMethod.Put, client, $"/api/work-tasks/{id}/status", new { status, version },
            await GetCsrfAsync(client));

    private static async Task<HttpResponseMessage> SetManagement(HttpClient client, Guid id, object body)
        => await Write(HttpMethod.Put, client, $"/api/work-tasks/{id}/management", body, await GetCsrfAsync(client));

    private static async Task<HttpResponseMessage> AddComment(HttpClient client, Guid id, object body)
        => await Write(HttpMethod.Post, client, $"/api/work-tasks/{id}/comments", body, await GetCsrfAsync(client));

    // An explicit null token means "no CSRF header at all".
    private static async Task<HttpResponseMessage> Write(HttpMethod method, HttpClient client, string path, object body,
        TestCsrfToken? csrf)
    {
        using var request = new HttpRequestMessage(method, path) { Content = JsonContent.Create(body) };
        if (csrf is not null) request.Headers.Add(csrf.HeaderName, csrf.RequestToken);
        return await client.SendAsync(request);
    }

    private static void Observe(Task? task)
    {
        if (task is null) return;
        _ = task.ContinueWith(completed => _ = completed.Exception, TaskScheduler.Default);
    }

    private sealed record TaskState(Status Status, DateTime? UpdatedAt, DateTime? CompletedAt, uint Version,
        Guid AssignedToId, TaskPriority Priority, DateOnly DueDate, string Title);

    private sealed class MutableClock(DateTimeOffset value) : TimeProvider
    {
        public DateTimeOffset Value { get; set; } = value;
        public override DateTimeOffset GetUtcNow() => Value;
    }

    // Pauses the flow around the first SaveChanges of its own context. The pause keeps the transaction
    // and the row locks of the assignment open until the test releases it.
    private sealed class PauseSaveChanges(bool before) : SaveChangesInterceptor
    {
        private readonly TaskCompletionSource ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int seen;

        public Task Ready => ready.Task;

        public void Release() => release.TrySetResult();

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (before && Interlocked.Increment(ref seen) == 1)
            {
                ready.TrySetResult();
                await release.Task.WaitAsync(Limit, cancellationToken);
            }
            return result;
        }

        public override async ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result,
            CancellationToken cancellationToken = default)
        {
            if (!before && Interlocked.Increment(ref seen) == 1)
            {
                ready.TrySetResult();
                await release.Task.WaitAsync(Limit, cancellationToken);
            }
            return result;
        }
    }

    // Signals that the flow reached a matching read before the statement is sent to PostgreSQL.
    private sealed class SignalReader(Func<string, bool> match) : DbCommandInterceptor
    {
        private readonly TaskCompletionSource ready = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Ready => ready.Task;

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (match(command.CommandText)) ready.TrySetResult();
            return ValueTask.FromResult(result);
        }
    }
}
