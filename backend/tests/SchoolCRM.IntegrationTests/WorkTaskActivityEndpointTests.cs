using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SchoolCRM.Application.Authentication;
using SchoolCRM.Application.Tasks;
using SchoolCRM.Domain.Tasks;
using SchoolCRM.Infrastructure.Persistence;
using SchoolCRM.Infrastructure.Tasks;
using Xunit;
using static SchoolCRM.IntegrationTests.AuthenticationTestClient;
using Status = SchoolCRM.Domain.Tasks.TaskStatus;

namespace SchoolCRM.IntegrationTests;

public sealed class WorkTaskActivityEndpointTests
{
    private static AppDbContext Context(AuthenticationTestDatabase database, params IInterceptor[] interceptors)
        => new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(database.ConnectionString).AddInterceptors(interceptors).Options);

    [PostgreSqlFact]
    public async Task CommentsAndHistoryRepeatTheOwnershipRuleOfTheCard()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var manager = await database.CreateUserAsync(AppRoles.Manager); var otherManager = await database.CreateUserAsync(AppRoles.Manager);
        var admin = await database.CreateUserAsync(AppRoles.Admin); var otherAdmin = await database.CreateUserAsync(AppRoles.Admin);
        var teacher = await database.CreateUserAsync(AppRoles.Teacher);
        using var owner = await Browser(database, manager); using var assignee = await Browser(database, admin);
        var task = await Create(owner, admin.Id);
        foreach (var path in new[] { $"/api/work-tasks/{task.Id}/comments", $"/api/work-tasks/{task.Id}/history" })
        {
            Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync(path)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await assignee.GetAsync(path)).StatusCode);
        }
        foreach (var account in new[] { otherManager, otherAdmin })
        {
            using var client = await Browser(database, account);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/work-tasks/{task.Id}/comments")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/work-tasks/{task.Id}/history")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await AddComment(client, task.Id, new { text = "Комментарий" })).StatusCode);
        }
        using var teacherClient = await Browser(database, teacher);
        Assert.Equal(HttpStatusCode.Forbidden, (await teacherClient.GetAsync($"/api/work-tasks/{task.Id}/comments")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await teacherClient.GetAsync($"/api/work-tasks/{task.Id}/history")).StatusCode);
        using var anonymous = database.Factory.CreateBrowser();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"/api/work-tasks/{task.Id}/comments")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"/api/work-tasks/{task.Id}/history")).StatusCode);
    }

    [PostgreSqlFact]
    public async Task CommentAcceptsOnlyTextAndStoresTheServerAuthorAndTime()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var manager = await database.CreateUserAsync(AppRoles.Manager); var admin = await database.CreateUserAsync(AppRoles.Admin);
        using var owner = await Browser(database, manager); using var assignee = await Browser(database, admin);
        var task = await Create(owner, admin.Id);
        foreach (var body in new object[] { new { text = "" }, new { text = "   " }, new { text = "текст\u0007" },
            new { text = new string('я', 4001) }, new { }, new { text = "текст", authorId = admin.Id },
            new { text = "текст", createdAt = "2020-01-01" }, new { text = "текст", taskId = task.Id } })
            Assert.Equal(HttpStatusCode.BadRequest, (await AddComment(owner, task.Id, body)).StatusCode);
        var before = DateTime.UtcNow.AddSeconds(-1);
        using var created = await AddComment(owner, task.Id, new { text = "  Первая строка\r\n\tВторая  " });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var value = (await created.Content.ReadFromJsonAsync<TaskCommentResponse>())!;
        Assert.Equal("Первая строка\r\n\tВторая", value.Text); Assert.Equal(manager.Id, value.Author.Id);
        Assert.InRange(value.CreatedAt, before, DateTime.UtcNow);
        using var reply = await AddComment(assignee, task.Id, new { text = "Ответ исполнителя" });
        Assert.Equal(HttpStatusCode.Created, reply.StatusCode);
        var page = (await owner.GetFromJsonAsync<TaskCommentPage>($"/api/work-tasks/{task.Id}/comments"))!;
        Assert.Equal(2, page.TotalCount);
        Assert.Equal("Ответ исполнителя", page.Items[0].Text);
        Assert.Equal("Первая строка\r\n\tВторая", page.Items[1].Text);
        // The comment never changes the assignment itself.
        var card = (await owner.GetFromJsonAsync<WorkTaskDetail>($"/api/work-tasks/{task.Id}"))!;
        Assert.Equal(task.Version, card.Version); Assert.Null(card.UpdatedAt);
    }

    [PostgreSqlFact]
    public async Task CommentRequiresFreshCsrfAndWorksOnTerminalAssignments()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var manager = await database.CreateUserAsync(AppRoles.Manager); var admin = await database.CreateUserAsync(AppRoles.Admin);
        using var owner = await Browser(database, manager); using var other = await Browser(database, await database.CreateUserAsync(AppRoles.Manager));
        var task = await Create(owner, admin.Id);
        foreach (var csrf in new TestCsrfToken?[] { null, new("bad", "X-CSRF-TOKEN"), await GetCsrfAsync(other) })
            Assert.Equal(HttpStatusCode.BadRequest, (await AddComment(owner, task.Id, new { text = "Текст" }, csrf)).StatusCode);
        Assert.Equal(0, (await owner.GetFromJsonAsync<TaskCommentPage>($"/api/work-tasks/{task.Id}/comments"))!.TotalCount);
        using var cancelled = await Cancel(owner, task.Id, task.Version);
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        using var late = await AddComment(owner, task.Id, new { text = "Комментарий к отменённому поручению" });
        Assert.Equal(HttpStatusCode.Created, late.StatusCode);
    }

    [PostgreSqlFact]
    public async Task ReassignmentRevokesTheAccessOfThePreviousAssignee()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var manager = await database.CreateUserAsync(AppRoles.Manager);
        var admin = await database.CreateUserAsync(AppRoles.Admin); var next = await database.CreateUserAsync(AppRoles.Admin);
        using var owner = await Browser(database, manager); using var previous = await Browser(database, admin); using var current = await Browser(database, next);
        var task = await Create(owner, admin.Id);
        using var comment = await AddComment(previous, task.Id, new { text = "До переназначения" });
        Assert.Equal(HttpStatusCode.Created, comment.StatusCode);
        using var update = await Manage(owner, task.Id,
            new { priority = "Normal", dueDate = "2026-12-01", assignedToId = next.Id, version = task.Version });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await previous.GetAsync($"/api/work-tasks/{task.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await previous.GetAsync($"/api/work-tasks/{task.Id}/comments")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await previous.GetAsync($"/api/work-tasks/{task.Id}/history")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await AddComment(previous, task.Id, new { text = "После переназначения" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await current.GetAsync($"/api/work-tasks/{task.Id}/comments")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await current.GetAsync($"/api/work-tasks/{task.Id}/history")).StatusCode);
        var page = (await current.GetFromJsonAsync<TaskCommentPage>($"/api/work-tasks/{task.Id}/comments"))!;
        Assert.Equal(1, page.TotalCount);
    }

    [PostgreSqlFact]
    public async Task CommentOfThePreviousAssigneeIsRejectedWhenReassignmentCommitsFirst()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var manager = await database.CreateUserAsync(AppRoles.Manager);
        var admin = await database.CreateUserAsync(AppRoles.Admin); var next = await database.CreateUserAsync(AppRoles.Admin);
        using var owner = await Browser(database, manager); using var previous = await Browser(database, admin);
        var task = await Create(owner, admin.Id);
        // The reassignment is committed first, the late comment of the previous assignee must not survive.
        using var update = await Manage(owner, task.Id,
            new { priority = "Normal", dueDate = "2026-12-01", assignedToId = next.Id, version = task.Version });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await AddComment(previous, task.Id, new { text = "Опоздавший комментарий" })).StatusCode);
        await using var db = Context(database);
        Assert.Equal(0, await db.TaskComments.AsNoTracking().CountAsync(c => c.TaskId == task.Id));
        Assert.Equal(1, await db.TaskHistoryEntries.AsNoTracking().CountAsync(h => h.TaskId == task.Id && h.EventType == TaskHistoryEventType.AssigneeChanged));
    }

    [PostgreSqlFact]
    public async Task CommentsAndHistoryUseServerPaginationWithoutExtraQueries()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var manager = await database.CreateUserAsync(AppRoles.Manager); var admin = await database.CreateUserAsync(AppRoles.Admin);
        var stranger = await database.CreateUserAsync(AppRoles.Admin);
        using var owner = await Browser(database, manager);
        var task = await Create(owner, admin.Id);
        for (var i = 0; i < 25; i++)
        {
            using var created = await AddComment(owner, task.Id, new { text = $"Комментарий {i}" });
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        }
        var commands = new Commands(); await using var measured = Context(database, commands);
        var service = new WorkTaskService(measured, new SchoolCalendar(TimeProvider.System, TimeZoneInfo.FindSystemTimeZoneById("Asia/Yekaterinburg")));
        // The ownership check keeps the role of the request: the manager scope filters the assignment by
        // its creator, the admin scope by its assignee. The unused branch is folded away by the query
        // translation, so the check stays one narrow statement instead of a broad OR.
        commands.Sql.Clear();
        var comments = await service.CommentsAsync(task.Id, manager.Id, true, false, new(1, 10), default);
        Assert.Equal(25, comments!.TotalCount); Assert.Equal(10, comments.Items.Count);
        // Three statements per call: the ownership check, the total count and the paged projection.
        Assert.Equal(3, commands.Sql.Count);
        Assert.Contains("\"CreatedById\"", commands.Sql[0]); Assert.Contains("\"Id\"", commands.Sql[0]);
        Assert.DoesNotContain("\"AssignedToId\"", commands.Sql[0]);
        Assert.Contains("count(", commands.Sql[1], StringComparison.OrdinalIgnoreCase);
        Assert.Contains("JOIN", commands.Sql[2]); Assert.Contains("LIMIT", commands.Sql[2]);
        Assert.DoesNotContain("PasswordHash", string.Join(";", commands.Sql)); Assert.DoesNotContain("SecurityStamp", string.Join(";", commands.Sql));
        var ordered = comments.Items.Select(c => c.Text).ToList();
        Assert.Equal(10, ordered.Distinct().Count());
        Assert.All(ordered, text => Assert.Contains(text, Enumerable.Range(0, 25).Select(i => $"Комментарий {i}")));
        // The admin scope checks the assignee of the same assignment with another user.
        commands.Sql.Clear();
        var adminComments = await service.CommentsAsync(task.Id, admin.Id, false, true, new(1, 10), default);
        Assert.NotNull(adminComments); Assert.Equal(25, adminComments!.TotalCount); Assert.Equal(10, adminComments.Items.Count);
        Assert.Equal(3, commands.Sql.Count);
        Assert.Contains("\"AssignedToId\"", commands.Sql[0]); Assert.Contains("\"Id\"", commands.Sql[0]);
        Assert.Contains("count(", commands.Sql[1], StringComparison.OrdinalIgnoreCase);
        Assert.Contains("JOIN", commands.Sql[2]); Assert.Contains("LIMIT", commands.Sql[2]);
        Assert.DoesNotContain("PasswordHash", string.Join(";", commands.Sql)); Assert.DoesNotContain("SecurityStamp", string.Join(";", commands.Sql));
        // Both roles together keep the complete ownership rule of the card.
        commands.Sql.Clear();
        var bothComments = await service.CommentsAsync(task.Id, manager.Id, true, true, new(1, 10), default);
        Assert.NotNull(bothComments); Assert.Equal(25, bothComments!.TotalCount);
        Assert.Equal(3, commands.Sql.Count);
        Assert.Contains("\"CreatedById\"", commands.Sql[0]); Assert.Contains("\"AssignedToId\"", commands.Sql[0]);
        Assert.Contains("\"Id\"", commands.Sql[0]);
        // A foreign user never reaches the comments: the ownership rule is not a role rule.
        Assert.Null(await service.CommentsAsync(task.Id, stranger.Id, false, true, new(1, 10), default));
        // The second page really skips: the projection carries the offset and the pages do not overlap.
        commands.Sql.Clear();
        var secondPage = await service.CommentsAsync(task.Id, manager.Id, true, false, new(2, 10), default);
        Assert.Equal(10, secondPage!.Items.Count);
        Assert.Equal(3, commands.Sql.Count);
        Assert.Contains("\"CreatedById\"", commands.Sql[0]); Assert.Contains("\"Id\"", commands.Sql[0]);
        Assert.Contains("count(", commands.Sql[1], StringComparison.OrdinalIgnoreCase);
        Assert.Contains("JOIN", commands.Sql[2]); Assert.Contains("LIMIT", commands.Sql[2]); Assert.Contains("OFFSET", commands.Sql[2]);
        Assert.DoesNotContain("PasswordHash", string.Join(";", commands.Sql)); Assert.DoesNotContain("SecurityStamp", string.Join(";", commands.Sql));
        Assert.Empty(comments.Items.Select(c => c.Id).Intersect(secondPage.Items.Select(c => c.Id)));
        commands.Sql.Clear();
        var history = await service.HistoryAsync(task.Id, manager.Id, true, false, new(1, 20), default);
        Assert.NotNull(history); Assert.Equal(1, history.TotalCount); // only the creation event
        // The same three statements: the ownership check, the total count and the paged projection.
        Assert.Equal(3, commands.Sql.Count);
        Assert.Contains("\"CreatedById\"", commands.Sql[0]); Assert.Contains("\"Id\"", commands.Sql[0]);
        Assert.DoesNotContain("\"AssignedToId\"", commands.Sql[0]);
        Assert.Contains("count(", commands.Sql[1], StringComparison.OrdinalIgnoreCase);
        Assert.Contains("JOIN", commands.Sql[2]); Assert.Contains("LIMIT", commands.Sql[2]);
        Assert.DoesNotContain("PasswordHash", string.Join(";", commands.Sql));
        Assert.DoesNotContain("SecurityStamp", string.Join(";", commands.Sql));
        // The history page beyond the first one keeps the same three statements and carries the offset.
        commands.Sql.Clear();
        var emptyHistory = await service.HistoryAsync(task.Id, manager.Id, true, false, new(2, 20), default);
        Assert.NotNull(emptyHistory); Assert.Equal(1, emptyHistory!.TotalCount); Assert.Empty(emptyHistory.Items);
        Assert.Equal(3, commands.Sql.Count);
        Assert.Contains("\"CreatedById\"", commands.Sql[0]); Assert.Contains("\"Id\"", commands.Sql[0]);
        Assert.Contains("count(", commands.Sql[1], StringComparison.OrdinalIgnoreCase);
        Assert.Contains("JOIN", commands.Sql[2]); Assert.Contains("LIMIT", commands.Sql[2]); Assert.Contains("OFFSET", commands.Sql[2]);
        // Pages are stable and validated.
        var second = await service.CommentsAsync(task.Id, manager.Id, true, false, new(3, 10), default);
        Assert.Equal(5, second!.Items.Count);
        var firstPage = await service.CommentsAsync(task.Id, manager.Id, true, false, new(1, 10), default);
        var middlePage = await service.CommentsAsync(task.Id, manager.Id, true, false, new(2, 10), default);
        var all = firstPage!.Items.Concat(middlePage!.Items).Concat(second.Items).Select(c => c.Id).ToList();
        Assert.Equal(25, all.Distinct().Count());
        Assert.NotEmpty(new TaskActivityQuery(0, 20).Validate()); Assert.NotEmpty(new TaskActivityQuery(1, 101).Validate());
        Assert.NotEmpty(new TaskActivityQuery(1000001, 20).Validate()); Assert.Empty(new TaskActivityQuery(1, 20).Validate());
    }

    [PostgreSqlFact]
    public async Task LegacyAssignmentsKeepAnEmptyHistoryWithoutInventedEvents()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var manager = await database.CreateUserAsync(AppRoles.Manager); var admin = await database.CreateUserAsync(AppRoles.Admin);
        await using var db = Context(database);
        var legacy = WorkTask.Create("Прежнее поручение", null, manager.Id, admin.Id, TaskPriority.High, new DateOnly(2026, 12, 1));
        db.WorkTasks.Add(legacy); await db.SaveChangesAsync();
        using var client = await Browser(database, manager);
        var history = (await client.GetFromJsonAsync<TaskHistoryPage>($"/api/work-tasks/{legacy.Id}/history"))!;
        Assert.Equal(0, history.TotalCount); Assert.Empty(history.Items);
        var comments = (await client.GetFromJsonAsync<TaskCommentPage>($"/api/work-tasks/{legacy.Id}/comments"))!;
        Assert.Equal(0, comments.TotalCount);
    }

    [PostgreSqlFact]
    public async Task HistoryShowsTheCurrentNamesOfTheActorsAndAssignees()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var manager = await database.CreateUserAsync(AppRoles.Manager); var admin = await database.CreateUserAsync(AppRoles.Admin);
        var next = await database.CreateUserAsync(AppRoles.Admin);
        using var owner = await Browser(database, manager); var task = await Create(owner, admin.Id);
        // A real reassignment gives the history an event with both the previous and the new assignee.
        using var update = await Manage(owner, task.Id,
            new { priority = "Normal", dueDate = "2026-12-01", assignedToId = next.Id, version = task.Version });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        using var comment = await AddComment(owner, task.Id, new { text = "Комментарий руководителя" });
        Assert.Equal(HttpStatusCode.Created, comment.StatusCode);
        // The names are read at request time: the stored events keep the stable identifiers only.
        await using (var db = Context(database))
        {
            (await db.Users.SingleAsync(u => u.Id == manager.Id)).DisplayName = "Руководитель";
            (await db.Users.SingleAsync(u => u.Id == admin.Id)).DisplayName = "Прежний исполнитель";
            (await db.Users.SingleAsync(u => u.Id == next.Id)).DisplayName = "Новый исполнитель";
            await db.SaveChangesAsync();
        }
        var history = (await owner.GetFromJsonAsync<TaskHistoryPage>($"/api/work-tasks/{task.Id}/history"))!;
        Assert.Equal(2, history.TotalCount);
        var creation = Assert.Single(history.Items, e => e.EventType == "Created");
        Assert.Equal(manager.Id, creation.Actor.Id); Assert.Equal("Руководитель", creation.Actor.DisplayName);
        var reassignment = Assert.Single(history.Items, e => e.EventType == "AssigneeChanged");
        Assert.Equal(manager.Id, reassignment.Actor.Id); Assert.Equal("Руководитель", reassignment.Actor.DisplayName);
        Assert.NotNull(reassignment.OldAssignee); Assert.Equal(admin.Id, reassignment.OldAssignee!.Id);
        Assert.Equal("Прежний исполнитель", reassignment.OldAssignee.DisplayName);
        Assert.NotNull(reassignment.NewAssignee); Assert.Equal(next.Id, reassignment.NewAssignee!.Id);
        Assert.Equal("Новый исполнитель", reassignment.NewAssignee.DisplayName);
        // The comment carries the same current author label.
        var comments = (await owner.GetFromJsonAsync<TaskCommentPage>($"/api/work-tasks/{task.Id}/comments"))!;
        var written = Assert.Single(comments.Items);
        Assert.Equal(manager.Id, written.Author.Id); Assert.Equal("Руководитель", written.Author.DisplayName);
        var body = await owner.GetStringAsync($"/api/work-tasks/{task.Id}/history");
        Assert.DoesNotContain("passwordHash", body); Assert.DoesNotContain("securityStamp", body); Assert.DoesNotContain("email", body);
    }

    private sealed class Commands : DbCommandInterceptor
    {
        public List<string> Sql { get; } = [];
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData data, InterceptionResult<DbDataReader> result, CancellationToken token = default)
        { Sql.Add(command.CommandText); return ValueTask.FromResult(result); }
    }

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

    private static async Task<HttpResponseMessage> Cancel(HttpClient client, Guid id, uint version)
        => await Write(client, HttpMethod.Post, $"/api/work-tasks/{id}/cancel", new { version }, await GetCsrfAsync(client));

    private static async Task<HttpResponseMessage> Manage(HttpClient client, Guid id, object body)
        => await Write(client, HttpMethod.Put, $"/api/work-tasks/{id}/management", body, await GetCsrfAsync(client));

    private static async Task<HttpResponseMessage> AddComment(HttpClient client, Guid id, object body)
        => await Write(client, HttpMethod.Post, $"/api/work-tasks/{id}/comments", body, await GetCsrfAsync(client));

    private static Task<HttpResponseMessage> AddComment(HttpClient client, Guid id, object body, TestCsrfToken? csrf)
        => Write(client, HttpMethod.Post, $"/api/work-tasks/{id}/comments", body, csrf);

    // An explicit null token means "no CSRF header at all"; the caller asked for the missing token case.
    private static async Task<HttpResponseMessage> Write(HttpClient client, HttpMethod method, string path, object body, TestCsrfToken? csrf)
    {
        using var request = new HttpRequestMessage(method, path) { Content = JsonContent.Create(body) };
        if (csrf is not null) request.Headers.Add(csrf.HeaderName, csrf.RequestToken);
        return await client.SendAsync(request);
    }
}
