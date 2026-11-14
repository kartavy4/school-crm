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
using Xunit;
using static SchoolCRM.IntegrationTests.AuthenticationTestClient;
using Status = SchoolCRM.Domain.Tasks.TaskStatus;

namespace SchoolCRM.IntegrationTests;

public sealed class WorkTaskManagementEndpointTests
{
    private static AppDbContext Context(AuthenticationTestDatabase database, params IInterceptor[] interceptors)
        => new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(database.ConnectionString).AddInterceptors(interceptors).Options);

    [PostgreSqlFact]
    public async Task ManagerControlsOnlyOwnAssignmentsAndAdminRoleAloneIsRejected()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var manager = await database.CreateUserAsync(AppRoles.Manager); var otherManager = await database.CreateUserAsync(AppRoles.Manager);
        var admin = await database.CreateUserAsync(AppRoles.Admin); var both = await database.CreateUserAsync(AppRoles.Manager, AppRoles.Admin);
        var teacher = await database.CreateUserAsync(AppRoles.Teacher);
        var selfOwner = await database.CreateUserAsync(AppRoles.Manager, AppRoles.Admin);
        using var owner = await Browser(database, manager);
        var task = await Create(owner, admin.Id);
        var foreign = await Create(await Browser(database, otherManager), both.Id);
        // The assignee must be an active Admin, so a self assignment uses an account with both roles.
        using var selfOwnerClient = await Browser(database, selfOwner);
        var selfAssigned = await Create(selfOwnerClient, selfOwner.Id);

        // A foreign assignment stays invisible for every manager, even for a manager+admin assignee.
        foreach (var (account, target) in new (TestAccount, WorkTaskDetail)[] { (otherManager, task), (both, foreign) })
        {
            using var client = await Browser(database, account);
            using var update = await Put(client, target.Id, Management(target, admin.Id, "Critical"));
            Assert.Equal(HttpStatusCode.NotFound, update.StatusCode);
            using var cancel = await Post(client, target.Id, new { version = target.Version });
            Assert.Equal(HttpStatusCode.NotFound, cancel.StatusCode);
        }
        // A pure admin may not control the manager fields at all.
        using var adminClient = await Browser(database, admin);
        Assert.Equal(HttpStatusCode.Forbidden, (await Put(adminClient, task.Id, Management(task, admin.Id, "Critical"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Post(adminClient, task.Id, new { version = task.Version })).StatusCode);
        // A teacher never reaches the manager scope.
        using var teacherClient = await Browser(database, teacher);
        Assert.Equal(HttpStatusCode.Forbidden, (await Put(teacherClient, task.Id, Management(task, admin.Id, "Critical"))).StatusCode);
        // An anonymous request is unauthenticated.
        using var anonymous = database.Factory.CreateBrowser();
        Assert.Equal(HttpStatusCode.Unauthorized, (await Put(anonymous, task.Id, Management(task, admin.Id, "Critical"))).StatusCode);
        // The creator manages the assignment, including one assigned to himself.
        using var saved = await Put(owner, task.Id, Management(task, admin.Id, "Critical"));
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        using var self = await Put(selfOwnerClient, selfAssigned.Id, Management(selfAssigned, selfOwner.Id, "High"));
        Assert.Equal(HttpStatusCode.OK, self.StatusCode);
        var selfValue = (await self.Content.ReadFromJsonAsync<WorkTaskDetail>())!;
        Assert.Equal("High", selfValue.Priority); Assert.Equal(selfOwner.Id, selfValue.AssignedTo.Id);
    }

    [PostgreSqlFact]
    public async Task ManagementAcceptsOnlyPriorityDeadlineAssigneeAndVersion()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var manager = await database.CreateUserAsync(AppRoles.Manager); var admin = await database.CreateUserAsync(AppRoles.Admin);
        using var client = await Browser(database, manager); var task = await Create(client, admin.Id);
        var bodies = new object[]
        {
            new { priority = "Critical", dueDate = "2026-12-20", assignedToId = admin.Id, version = task.Version, title = "Лишнее поле" },
            new { priority = "Critical", dueDate = "2026-12-20", assignedToId = admin.Id, version = task.Version, status = "Completed" },
            new { priority = "Critical", dueDate = "2026-12-20", assignedToId = admin.Id, version = task.Version, completedAt = "2020-01-01" },
            new { priority = "critical", dueDate = "2026-12-20", assignedToId = admin.Id, version = task.Version },
            new { priority = "0", dueDate = "2026-12-20", assignedToId = admin.Id, version = task.Version },
            new { priority = "Critical", dueDate = "2026-12-20", version = task.Version },
            new { priority = "Critical", dueDate = (string?)null, assignedToId = admin.Id, version = task.Version },
            new { priority = "Critical", dueDate = "2026-12-20", assignedToId = Guid.Empty, version = task.Version },
            new { priority = "Critical", dueDate = "2026-12-20", assignedToId = admin.Id },
            new { priority = "Critical", dueDate = "2026-12-20", assignedToId = admin.Id, version = 0 },
            new { priority = "Critical", dueDate = "2026-12-20", assignedToId = admin.Id, version = task.Version.ToString() },
            new { priority = "Critical", dueDate = "2026-12-20", assignedToId = admin.Id, version = 4294967296L },
            new { priority = "Critical", dueDate = "2026-12-20", assignedToId = admin.Id, version = -1 },
        };
        foreach (var body in bodies) Assert.Equal(HttpStatusCode.BadRequest, (await Put(client, task.Id, body)).StatusCode);
        foreach (var raw in new[] { "{}", "{", "{\"priority\":\"Critical\",\"dueDate\":\"2026-12-20\",\"assignedToId\":\"" + admin.Id + "\"}" })
        {
            using var request = new HttpRequestMessage(HttpMethod.Put, $"/api/work-tasks/{task.Id}/management")
            { Content = new StringContent(raw, Encoding.UTF8, "application/json") };
            var token = await GetCsrfAsync(client); request.Headers.Add(token.HeaderName, token.RequestToken);
            using var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode); Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        }
        // Nothing was written and the version did not move.
        var stored = await Read(client, task.Id);
        Assert.Equal("Normal", stored.Priority); Assert.Equal(task.DueDate, stored.DueDate); Assert.Equal(task.AssignedTo.Id, stored.AssignedTo.Id);
        Assert.Equal(task.Version, stored.Version); Assert.Null(stored.UpdatedAt);
    }

    [PostgreSqlFact]
    public async Task ManagementRequiresFreshIdentityBoundCsrfToken()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var manager = await database.CreateUserAsync(AppRoles.Manager); var admin = await database.CreateUserAsync(AppRoles.Admin);
        using var client = await Browser(database, manager); using var other = await Browser(database, await database.CreateUserAsync(AppRoles.Manager));
        var task = await Create(client, admin.Id); var body = Management(task, admin.Id, "Critical");
        await using var db = Context(database);
        var historyBefore = await db.TaskHistoryEntries.AsNoTracking().CountAsync(h => h.TaskId == task.Id);
        // The explicit null token sends no CSRF header at all, so the missing token case is really tested.
        foreach (var csrf in new TestCsrfToken?[] { null, new("bad", "X-CSRF-TOKEN"), await GetCsrfAsync(other) })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await Put(client, task.Id, body, csrf)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await Post(client, task.Id, new { version = task.Version }, csrf)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await Comment(client, task.Id, new { text = "Комментарий" }, csrf)).StatusCode);
        }
        // None of the three writes changed the assignment, its history or the comments.
        var stored = await db.WorkTasks.AsNoTracking().Where(t => t.Id == task.Id)
            .Select(t => new { Priority = t.Priority.ToString(), Version = EF.Property<uint>(t, "Version") }).SingleAsync();
        Assert.Equal("Normal", stored.Priority); Assert.Equal(task.Version, stored.Version);
        Assert.Equal(historyBefore, await db.TaskHistoryEntries.AsNoTracking().CountAsync(h => h.TaskId == task.Id));
        Assert.Equal(0, await db.TaskComments.AsNoTracking().CountAsync(c => c.TaskId == task.Id));
        Assert.Equal(HttpStatusCode.OK, (await Put(client, task.Id, body)).StatusCode);
    }

    [PostgreSqlTheory]
    [InlineData("disabled", 401)] [InlineData("revoked", 401)] [InlineData("password", 403)]
    public async Task SessionGuardsProtectManagerControl(string mode, int expected)
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var manager = await database.CreateUserAsync(AppRoles.Manager); var admin = await database.CreateUserAsync(AppRoles.Admin);
        using var client = await Browser(database, manager); var task = await Create(client, admin.Id);
        var csrf = await GetCsrfAsync(client);
        await using var db = Context(database); var user = await db.Users.SingleAsync(u => u.Id == manager.Id);
        if (mode == "disabled") user.IsActive = false;
        if (mode == "revoked") user.SecurityStamp = Guid.NewGuid().ToString();
        if (mode == "password") user.MustChangePassword = true;
        await db.SaveChangesAsync();
        Assert.Equal(expected, (int)(await Put(client, task.Id, Management(task, admin.Id, "Critical"), csrf)).StatusCode);
        Assert.Equal(expected, (int)(await Post(client, task.Id, new { version = task.Version }, csrf)).StatusCode);
        await using var verify = Context(database);
        var stored = await verify.WorkTasks.AsNoTracking().Where(t => t.Id == task.Id)
            .Select(t => new { Priority = t.Priority.ToString(), Version = EF.Property<uint>(t, "Version") }).SingleAsync();
        Assert.Equal("Normal", stored.Priority); Assert.Equal(task.Version, stored.Version);
    }

    [PostgreSqlFact]
    public async Task ManagementWritesOnlyChangedFieldsAndRecordsOneEventPerChange()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var manager = await database.CreateUserAsync(AppRoles.Manager); var admin = await database.CreateUserAsync(AppRoles.Admin);
        var next = await database.CreateUserAsync(AppRoles.Admin);
        using var client = await Browser(database, manager); var task = await Create(client, admin.Id);
        using var response = await Put(client, task.Id, new { priority = "Critical", dueDate = "2026-12-20", assignedToId = next.Id, version = task.Version });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var value = (await response.Content.ReadFromJsonAsync<WorkTaskDetail>())!;
        Assert.Equal("Critical", value.Priority); Assert.Equal(new DateOnly(2026, 12, 20), value.DueDate); Assert.Equal(next.Id, value.AssignedTo.Id);
        Assert.NotEqual(task.Version, value.Version); Assert.NotNull(value.UpdatedAt); Assert.Equal(DateTimeKind.Utc, value.UpdatedAt!.Value.Kind);
        Assert.Equal(task.Title, value.Title); Assert.Equal(task.Description, value.Description); Assert.Equal(task.CreatedBy.Id, value.CreatedBy.Id);
        Assert.Equal(task.Status, value.Status); Assert.Null(value.CompletedAt);
        var history = (await client.GetFromJsonAsync<TaskHistoryPage>($"/api/work-tasks/{task.Id}/history"))!;
        var events = history.Items.Where(e => e.EventType != "Created").ToList();
        Assert.Equal(3, events.Count);
        Assert.Contains(events, e => e.EventType == "PriorityChanged" && e.OldPriority == "Normal" && e.NewPriority == "Critical");
        Assert.Contains(events, e => e.EventType == "DueDateChanged" && e.OldDueDate == task.DueDate && e.NewDueDate == new DateOnly(2026, 12, 20));
        Assert.Contains(events, e => e.EventType == "AssigneeChanged" && e.NewAssignee?.Id == next.Id);
        Assert.All(events, e => Assert.Equal(value.UpdatedAt, e.CreatedAt));
        Assert.All(history.Items, e => Assert.Equal(manager.Id, e.Actor.Id));
    }

    [PostgreSqlFact]
    public async Task UnchangedManagementIsANoOpWithoutUpdateTimestampOrHistory()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var manager = await database.CreateUserAsync(AppRoles.Manager); var admin = await database.CreateUserAsync(AppRoles.Admin);
        using var client = await Browser(database, manager); var task = await Create(client, admin.Id);
        await using var db = Context(database);
        var before = await db.WorkTasks.AsNoTracking().Where(t => t.Id == task.Id)
            .Select(t => new { Version = EF.Property<uint>(t, "Version"), t.UpdatedAt }).SingleAsync();
        var historyBefore = await db.TaskHistoryEntries.AsNoTracking().CountAsync(h => h.TaskId == task.Id);
        using var response = await Put(client, task.Id, new { priority = task.Priority, dueDate = task.DueDate.ToString("yyyy-MM-dd"), assignedToId = task.AssignedTo.Id, version = task.Version });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var value = (await response.Content.ReadFromJsonAsync<WorkTaskDetail>())!;
        Assert.Equal(task.Version, value.Version); Assert.Null(value.UpdatedAt);
        var after = await db.WorkTasks.AsNoTracking().Where(t => t.Id == task.Id)
            .Select(t => new { Version = EF.Property<uint>(t, "Version"), t.UpdatedAt }).SingleAsync();
        Assert.Equal(before, after);
        Assert.Equal(historyBefore, await db.TaskHistoryEntries.AsNoTracking().CountAsync(h => h.TaskId == task.Id));
    }

    [PostgreSqlFact]
    public async Task StaleManagementAndCancellationAreRejectedWithoutAnyWrite()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var manager = await database.CreateUserAsync(AppRoles.Manager); var admin = await database.CreateUserAsync(AppRoles.Admin);
        using var client = await Browser(database, manager); var task = await Create(client, admin.Id);
        await using var db = Context(database);
        var historyBefore = await db.TaskHistoryEntries.AsNoTracking().CountAsync(h => h.TaskId == task.Id);
        using var stale = await Put(client, task.Id, new { priority = "Critical", dueDate = "2026-12-20", assignedToId = admin.Id, version = task.Version + 5 });
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode); Assert.Contains("work_task_stale_version", await stale.Content.ReadAsStringAsync());
        using var staleCancel = await Post(client, task.Id, new { version = task.Version + 5 });
        Assert.Equal(HttpStatusCode.Conflict, staleCancel.StatusCode); Assert.Contains("work_task_stale_version", await staleCancel.Content.ReadAsStringAsync());
        Assert.Equal(historyBefore, await db.TaskHistoryEntries.AsNoTracking().CountAsync(h => h.TaskId == task.Id));
        Assert.Equal("Normal", (await Read(client, task.Id)).Priority);
        Assert.Equal(Status.New, (await db.WorkTasks.AsNoTracking().SingleAsync(t => t.Id == task.Id)).Status);
    }

    [PostgreSqlFact]
    public async Task CancelFollowsTheAssignmentStateAndIsIdempotent()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var manager = await database.CreateUserAsync(AppRoles.Manager); var admin = await database.CreateUserAsync(AppRoles.Admin);
        using var client = await Browser(database, manager);
        var task = await Create(client, admin.Id);
        using var cancelled = await Post(client, task.Id, new { version = task.Version });
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        var value = (await cancelled.Content.ReadFromJsonAsync<WorkTaskDetail>())!;
        Assert.Equal("Cancelled", value.Status); Assert.NotNull(value.UpdatedAt); Assert.Null(value.CompletedAt);
        Assert.NotEqual(task.Version, value.Version);
        await using var db = Context(database);
        var events = await db.TaskHistoryEntries.AsNoTracking().Where(h => h.TaskId == task.Id && h.EventType == TaskHistoryEventType.Cancelled).ToListAsync();
        Assert.Single(events); Assert.Equal(Status.New, events[0].OldStatus); Assert.Equal(Status.Cancelled, events[0].NewStatus);
        // A second cancellation of an already cancelled assignment is a confirmed no-op.
        var stored = await db.WorkTasks.AsNoTracking().Where(t => t.Id == task.Id)
            .Select(t => new { Version = EF.Property<uint>(t, "Version"), t.UpdatedAt }).SingleAsync();
        using var again = await Post(client, task.Id, new { version = value.Version });
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        var unchanged = await db.WorkTasks.AsNoTracking().Where(t => t.Id == task.Id)
            .Select(t => new { Version = EF.Property<uint>(t, "Version"), t.UpdatedAt }).SingleAsync();
        Assert.Equal(stored, unchanged);
        Assert.Equal(1, await db.TaskHistoryEntries.AsNoTracking().CountAsync(h => h.TaskId == task.Id && h.EventType == TaskHistoryEventType.Cancelled));
    }

    [PostgreSqlFact]
    public async Task CancelAcceptsOnlyTheExpectedVersion()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var manager = await database.CreateUserAsync(AppRoles.Manager); var admin = await database.CreateUserAsync(AppRoles.Admin);
        using var client = await Browser(database, manager); var task = await Create(client, admin.Id);
        foreach (var body in new object[]
        {
            new { },                                              // the version is missing
            new { version = 0 },                                  // a zero version
            new { version = "1" },                                // a string version
            new { version = 4294967296L },                        // a version above the range
            new { version = (uint?)null },                        // a null version
            new { version = task.Version, reason = "Лишнее поле" }, // a field outside the contract
            new { version = task.Version, status = "Cancelled" },
        })
            Assert.Equal(HttpStatusCode.BadRequest, (await Post(client, task.Id, body)).StatusCode);
        // Nothing was written: the assignment is still active, the version did not move and no event appeared.
        await using var db = Context(database);
        var stored = await db.WorkTasks.AsNoTracking().Where(t => t.Id == task.Id)
            .Select(t => new { Status = t.Status, Version = EF.Property<uint>(t, "Version"), t.UpdatedAt }).SingleAsync();
        Assert.Equal(Status.New, stored.Status); Assert.Equal(task.Version, stored.Version); Assert.Null(stored.UpdatedAt);
        Assert.Equal(0, await db.TaskHistoryEntries.AsNoTracking().CountAsync(h => h.TaskId == task.Id && h.EventType == TaskHistoryEventType.Cancelled));
        using var cancelled = await Post(client, task.Id, new { version = task.Version });
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
    }

    [PostgreSqlFact]
    public async Task ManagementOfACompletedAssignmentKeepsItsStatusAndCompletionDate()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var manager = await database.CreateUserAsync(AppRoles.Manager); var admin = await database.CreateUserAsync(AppRoles.Admin);
        var next = await database.CreateUserAsync(AppRoles.Admin);
        using var client = await Browser(database, manager); using var adminClient = await Browser(database, admin);
        var task = await Create(client, admin.Id);
        using var completed = await SetStatus(adminClient, task.Id, "Completed", task.Version);
        Assert.Equal(HttpStatusCode.OK, completed.StatusCode);
        var done = (await completed.Content.ReadFromJsonAsync<WorkTaskDetail>())!;
        Assert.Equal("Completed", done.Status); Assert.NotNull(done.CompletedAt);
        // The manager still corrects the priority, the deadline and the assignee of a completed assignment.
        using var updated = await Put(client, task.Id, new { priority = "Critical", dueDate = "2026-12-20", assignedToId = next.Id, version = done.Version });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var value = (await updated.Content.ReadFromJsonAsync<WorkTaskDetail>())!;
        Assert.Equal("Critical", value.Priority); Assert.Equal(new DateOnly(2026, 12, 20), value.DueDate); Assert.Equal(next.Id, value.AssignedTo.Id);
        Assert.Equal("Completed", value.Status); Assert.Equal(done.CompletedAt, value.CompletedAt);
        // A completed assignment cannot be cancelled and the completion event stays in the history.
        using var refused = await Post(client, task.Id, new { version = value.Version });
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Contains("work_task_invalid_transition", await refused.Content.ReadAsStringAsync());
        var history = (await client.GetFromJsonAsync<TaskHistoryPage>($"/api/work-tasks/{task.Id}/history"))!;
        Assert.Contains(history.Items, e => e.EventType == "Completed" && e.NewStatus == "Completed");
        Assert.Contains(history.Items, e => e.EventType == "AssigneeChanged" && e.NewAssignee?.Id == next.Id);
    }

    [PostgreSqlFact]
    public async Task CompletedAssignmentCannotBeCancelledAndCancelBeatsCompletion()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var manager = await database.CreateUserAsync(AppRoles.Manager); var admin = await database.CreateUserAsync(AppRoles.Admin);
        using var client = await Browser(database, manager); using var adminClient = await Browser(database, admin);
        var task = await Create(client, admin.Id);
        using var completed = await SetStatus(adminClient, task.Id, "Completed", task.Version);
        Assert.Equal(HttpStatusCode.OK, completed.StatusCode);
        var done = (await completed.Content.ReadFromJsonAsync<WorkTaskDetail>())!;
        using var refused = await Post(client, task.Id, new { version = done.Version });
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode); Assert.Contains("work_task_invalid_transition", await refused.Content.ReadAsStringAsync());
        await using var db = Context(database);
        Assert.Equal(Status.Completed, (await db.WorkTasks.AsNoTracking().SingleAsync(t => t.Id == task.Id)).Status);
        Assert.NotNull((await db.WorkTasks.AsNoTracking().SingleAsync(t => t.Id == task.Id)).CompletedAt);
        // The cancellation of an active assignment wins over a later completion of the same version.
        var second = await Create(client, admin.Id);
        using var cancel = await Post(client, second.Id, new { version = second.Version });
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
        using var late = await SetStatus(adminClient, second.Id, "Completed", second.Version);
        Assert.Equal(HttpStatusCode.Conflict, late.StatusCode);
        Assert.Equal(Status.Cancelled, (await db.WorkTasks.AsNoTracking().SingleAsync(t => t.Id == second.Id)).Status);
    }

    [PostgreSqlFact]
    public async Task CompetingManagerUpdatesLeaveOneWinnerAndNoPartialHistory()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var manager = await database.CreateUserAsync(AppRoles.Manager); var admin = await database.CreateUserAsync(AppRoles.Admin);
        using var first = await Browser(database, manager); using var second = await Browser(database, manager);
        var task = await Create(first, admin.Id);
        var replies = await Task.WhenAll(
            Put(first, task.Id, new { priority = "Critical", dueDate = "2026-12-20", assignedToId = admin.Id, version = task.Version }),
            Put(second, task.Id, new { priority = "Low", dueDate = "2026-12-21", assignedToId = admin.Id, version = task.Version }));
        using var success = Assert.Single(replies, r => r.StatusCode == HttpStatusCode.OK);
        using var conflict = Assert.Single(replies, r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Contains("work_task_stale_version", await conflict.Content.ReadAsStringAsync());
        var value = (await success.Content.ReadFromJsonAsync<WorkTaskDetail>())!;
        await using var db = Context(database);
        var stored = await db.WorkTasks.AsNoTracking().Where(t => t.Id == task.Id)
            .Select(t => new { Priority = t.Priority.ToString(), t.DueDate, Version = EF.Property<uint>(t, "Version") }).SingleAsync();
        Assert.Equal(value.Priority, stored.Priority); Assert.Equal(value.DueDate, stored.DueDate);
        Assert.Equal(value.Version, stored.Version);
        var events = await db.TaskHistoryEntries.AsNoTracking().Where(h => h.TaskId == task.Id && h.EventType != TaskHistoryEventType.Created).ToListAsync();
        Assert.Equal(2, events.Count); // only the fields that really changed
        Assert.Equal(value.UpdatedAt, events[0].CreatedAt);
    }

    [PostgreSqlFact]
    public async Task InactiveAssigneeIsRejectedOnReassignmentButDoesNotBlockOtherFields()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var manager = await database.CreateUserAsync(AppRoles.Manager); var admin = await database.CreateUserAsync(AppRoles.Admin);
        var disabled = await database.CreateUserAsync(AppRoles.Admin);
        using var client = await Browser(database, manager);
        await using (var db = Context(database))
        {
            (await db.Users.SingleAsync(u => u.Id == disabled.Id)).IsActive = false; await db.SaveChangesAsync();
        }
        var task = await Create(client, admin.Id);
        using var refused = await Put(client, task.Id, new { priority = "Critical", dueDate = "2026-12-20", assignedToId = disabled.Id, version = task.Version });
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        var stored = await Read(client, task.Id);
        Assert.Equal("Normal", stored.Priority); Assert.Equal(task.Version, stored.Version);
        // The unchanged inactive assignee does not block the other manager fields.
        await using (var db = Context(database))
        {
            (await db.Users.SingleAsync(u => u.Id == admin.Id)).IsActive = false; await db.SaveChangesAsync();
        }
        using var allowed = await Put(client, task.Id, new { priority = "Critical", dueDate = "2026-12-20", assignedToId = admin.Id, version = task.Version });
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        Assert.Equal("Critical", (await Read(client, task.Id)).Priority);
    }

    [PostgreSqlFact]
    public async Task CreateAndStatusChangesRecordHistoryEventsExactlyOnce()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var manager = await database.CreateUserAsync(AppRoles.Manager); var admin = await database.CreateUserAsync(AppRoles.Admin);
        using var client = await Browser(database, manager); using var adminClient = await Browser(database, admin);
        var task = await Create(client, admin.Id);
        await using var db = Context(database);
        var created = await db.TaskHistoryEntries.AsNoTracking().Where(h => h.TaskId == task.Id).ToListAsync();
        var creation = Assert.Single(created);
        Assert.Equal(TaskHistoryEventType.Created, creation.EventType); Assert.Equal(manager.Id, creation.ActorId);
        Assert.Equal((await db.WorkTasks.AsNoTracking().SingleAsync(t => t.Id == task.Id)).CreatedAt, creation.CreatedAt);
        using var response = await SetStatus(adminClient, task.Id, "Completed", task.Version);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var events = await db.TaskHistoryEntries.AsNoTracking().Where(h => h.TaskId == task.Id).OrderBy(h => h.CreatedAt).ToListAsync();
        Assert.Equal(2, events.Count);
        Assert.Equal(TaskHistoryEventType.Completed, events[1].EventType);
        Assert.Equal(Status.New, events[1].OldStatus); Assert.Equal(Status.Completed, events[1].NewStatus);
        var updated = await db.WorkTasks.AsNoTracking().SingleAsync(t => t.Id == task.Id);
        Assert.Equal(updated.UpdatedAt, events[1].CreatedAt);
    }

    private static object Management(WorkTaskDetail task, Guid assignee, string priority) => new
    { priority, dueDate = task.DueDate.ToString("yyyy-MM-dd"), assignedToId = assignee, version = task.Version };

    private static async Task<HttpClient> Browser(AuthenticationTestDatabase database, TestAccount account)
    { var client = database.Factory.CreateBrowser(); (await LoginAsync(client, account)).EnsureSuccessStatusCode(); return client; }

    private static async Task<WorkTaskDetail> Create(HttpClient client, Guid assignee)
    {
        var csrf = await GetCsrfAsync(client);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/work-tasks")
        { Content = JsonContent.Create(new
        { title = "Вымышленное поручение", description = "Описание", assignedToId = assignee, priority = "Normal", dueDate = "2026-12-01", equipmentId = (Guid?)null }) };
        request.Headers.Add(csrf.HeaderName, csrf.RequestToken);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode); return (await response.Content.ReadFromJsonAsync<WorkTaskDetail>())!;
    }

    private static async Task<WorkTaskDetail> Read(HttpClient client, Guid id)
        => (await client.GetFromJsonAsync<WorkTaskDetail>($"/api/work-tasks/{id}"))!;

    private static async Task<HttpResponseMessage> SetStatus(HttpClient client, Guid id, string status, uint version)
    {
        var csrf = await GetCsrfAsync(client);
        using var request = new HttpRequestMessage(HttpMethod.Put, $"/api/work-tasks/{id}/status")
        { Content = JsonContent.Create(new { status, version }) };
        request.Headers.Add(csrf.HeaderName, csrf.RequestToken);
        return await client.SendAsync(request);
    }

    private static async Task<HttpResponseMessage> Put(HttpClient client, Guid id, object body)
        => await Write(HttpMethod.Put, client, $"/api/work-tasks/{id}/management", body, await GetCsrfAsync(client));

    private static Task<HttpResponseMessage> Put(HttpClient client, Guid id, object body, TestCsrfToken? csrf)
        => Write(HttpMethod.Put, client, $"/api/work-tasks/{id}/management", body, csrf);

    private static async Task<HttpResponseMessage> Post(HttpClient client, Guid id, object body)
        => await Write(HttpMethod.Post, client, $"/api/work-tasks/{id}/cancel", body, await GetCsrfAsync(client));

    private static Task<HttpResponseMessage> Post(HttpClient client, Guid id, object body, TestCsrfToken? csrf)
        => Write(HttpMethod.Post, client, $"/api/work-tasks/{id}/cancel", body, csrf);

    private static async Task<HttpResponseMessage> Comment(HttpClient client, Guid id, object body)
        => await Write(HttpMethod.Post, client, $"/api/work-tasks/{id}/comments", body, await GetCsrfAsync(client));

    private static Task<HttpResponseMessage> Comment(HttpClient client, Guid id, object body, TestCsrfToken? csrf)
        => Write(HttpMethod.Post, client, $"/api/work-tasks/{id}/comments", body, csrf);

    // An explicit null token means "no CSRF header at all"; the caller asked for the missing token case.
    private static async Task<HttpResponseMessage> Write(HttpMethod method, HttpClient client, string path, object body, TestCsrfToken? csrf)
    {
        using var request = new HttpRequestMessage(method, path) { Content = JsonContent.Create(body) };
        if (csrf is not null) request.Headers.Add(csrf.HeaderName, csrf.RequestToken);
        return await client.SendAsync(request);
    }
}
