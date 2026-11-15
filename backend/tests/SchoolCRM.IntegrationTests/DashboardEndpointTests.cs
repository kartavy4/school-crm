using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using SchoolCRM.Application.Authentication;
using SchoolCRM.Application.Dashboard;
using SchoolCRM.Application.Tasks;
using SchoolCRM.Application.Tickets;
using SchoolCRM.Domain.Tickets;
using SchoolCRM.Infrastructure.Identity;
using SchoolCRM.Infrastructure.Persistence;
using Xunit;
using static SchoolCRM.IntegrationTests.AuthenticationTestClient;
using TaskStatus = SchoolCRM.Domain.Tasks.TaskStatus;
using TaskHistoryEntry = SchoolCRM.Domain.Tasks.TaskHistoryEntry;
using TaskHistoryEventType = SchoolCRM.Domain.Tasks.TaskHistoryEventType;
using WorkTaskEntity = SchoolCRM.Domain.Tasks.WorkTask;

namespace SchoolCRM.IntegrationTests;

public sealed class DashboardEndpointTests
{
    private static readonly CreateTicketRequest TicketInput = new("  Не работает принтер  ", "  Ошибка печати  ", "PrintersScanners", null, null);
    private const long NumberOffset = 900_000;

    [PostgreSqlTheory]
    [InlineData(null, 401, 401, 401, 401, 401)]
    [InlineData("Teacher", 403, 403, 403, 403, 200)]
    [InlineData("Manager", 403, 200, 403, 403, 403)]
    [InlineData("Admin", 200, 403, 200, 200, 403)]
    [InlineData("Admin,Teacher", 200, 403, 200, 200, 200)]
    [InlineData("Admin,Manager", 200, 200, 200, 200, 403)]
    [InlineData("Manager,Teacher", 403, 200, 403, 403, 200)]
    public async Task EndpointPoliciesFollowTheRolesOfTheCaller(string? roles, int admin, int manager, int work, int history, int teacher)
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        using var client = database.Factory.CreateBrowser();
        if (roles is not null)
            (await LoginAsync(client, await database.CreateUserAsync(roles.Split(',')))).EnsureSuccessStatusCode();
        foreach (var (path, expected) in new[]
        {
            ("/api/dashboard/admin", admin), ("/api/dashboard/manager", manager), ("/api/dashboard/admin/work", work),
            ("/api/dashboard/admin/history", history), ("/api/dashboard/teacher", teacher)
        })
        {
            using var response = await client.GetAsync(path);
            Assert.Equal(expected, (int)response.StatusCode);
            if (expected != 401) Assert.True(response.Headers.CacheControl?.NoStore);
        }
        // The dashboard is read-only: state-changing methods are rejected.
        foreach (var method in new[] { HttpMethod.Post, HttpMethod.Put, HttpMethod.Patch, HttpMethod.Delete })
            Assert.Equal(HttpStatusCode.MethodNotAllowed, (await Send(client, method, "/api/dashboard/admin")).StatusCode);
    }

    [PostgreSqlFact]
    public async Task AdminPanelCountsAllTicketsAndOnlyOwnAssignments()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var admin = await database.CreateUserAsync(AppRoles.Admin);
        var otherAdmin = await database.CreateUserAsync(AppRoles.Admin);
        var manager = await database.CreateUserAsync(AppRoles.Manager);
        var teacher = await database.CreateUserAsync(AppRoles.Teacher);
        var otherTeacher = await database.CreateUserAsync(AppRoles.Teacher);
        using var adminBrowser = await Browser(database, admin);
        using var otherAdminBrowser = await Browser(database, otherAdmin);
        using var managerBrowser = await Browser(database, manager);
        using var teacherBrowser = await Browser(database, teacher);
        using var otherTeacherBrowser = await Browser(database, otherTeacher);

        await CreateTicket(teacherBrowser, TicketInput);
        await CreateTicket(otherTeacherBrowser, TicketInput);
        var ownTask = await CreateTask(managerBrowser, admin.Id, "Critical", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-3)));
        await CreateTask(managerBrowser, otherAdmin.Id, "Critical", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-3)));

        var panel = await adminBrowser.GetFromJsonAsync<AdminDashboard>("/api/dashboard/admin");
        Assert.NotNull(panel);
        Assert.Equal(2, panel.NewTickets);
        Assert.Equal(0, panel.InProgressTickets);
        Assert.Equal(2, panel.ActiveTickets);
        Assert.Equal(1, panel.ActiveTasks);
        Assert.Equal(1, panel.OverdueTasks);
        Assert.Equal(0, panel.CriticalTickets);
        Assert.Equal(1, panel.CriticalTasks);
        // Recent tickets follow the existing administrator right and cover every ticket of the school.
        Assert.Equal(2, panel.RecentTickets.Count);
        Assert.Contains(panel.RecentTickets, t => t.AuthorName == otherTeacher.DisplayName);
        // The urgent card shows the own critical assignment and no foreign one.
        Assert.Equal([ownTask.Id], panel.UrgentItems.Select(item => item.Id));

        var foreign = await otherAdminBrowser.GetFromJsonAsync<AdminDashboard>("/api/dashboard/admin");
        Assert.NotNull(foreign);
        Assert.Equal(2, foreign.NewTickets);
        Assert.Equal(1, foreign.ActiveTasks);
        Assert.Single(foreign.UrgentItems);
        Assert.DoesNotContain(panel.UrgentItems, item => item.Id == foreign.UrgentItems[0].Id);

        // The numbers must match the database, not a cached snapshot.
        await using var scope = database.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(await db.Tickets.CountAsync(t => t.Status == TicketStatus.New), panel.NewTickets);
        Assert.Equal(await db.Tickets.CountAsync(t => t.Status == TicketStatus.New || t.Status == TicketStatus.InProgress || t.Status == TicketStatus.Waiting), panel.ActiveTickets);
        Assert.Equal(await db.WorkTasks.CountAsync(t => t.AssignedToId == admin.Id && (t.Status == TaskStatus.New || t.Status == TaskStatus.InProgress || t.Status == TaskStatus.Blocked)), panel.ActiveTasks);
        Assert.Equal(await db.WorkTasks.CountAsync(t => t.AssignedToId == otherAdmin.Id), foreign.ActiveTasks);
        Assert.Equal(2, await db.Tickets.CountAsync());
    }

    [PostgreSqlFact]
    public async Task UnifiedWorkContainsOnlyOwnActiveAssignmentsSortedByPriorityAndDeadline()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var admin = await database.CreateUserAsync(AppRoles.Admin);
        var otherAdmin = await database.CreateUserAsync(AppRoles.Admin);
        var manager = await database.CreateUserAsync(AppRoles.Manager);
        var teacher = await database.CreateUserAsync(AppRoles.Teacher);
        using var adminBrowser = await Browser(database, admin);
        using var managerBrowser = await Browser(database, manager);
        using var teacherBrowser = await Browser(database, teacher);

        var ticket = await CreateTicket(teacherBrowser, TicketInput);
        var foreignTicket = await CreateTicket(teacherBrowser, TicketInput);
        await AssignTicket(adminBrowser, ticket.Id, admin.Id);
        await AssignTicket(adminBrowser, foreignTicket.Id, otherAdmin.Id);
        var lowTask = await CreateTask(managerBrowser, admin.Id, "Low", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)));
        var criticalTask = await CreateTask(managerBrowser, admin.Id, "Critical", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)));
        var foreignTask = await CreateTask(managerBrowser, otherAdmin.Id, "Critical", DateOnly.FromDateTime(DateTime.UtcNow));

        var page = await adminBrowser.GetFromJsonAsync<UnifiedWorkPage>("/api/dashboard/admin/work");
        Assert.NotNull(page);
        Assert.Equal(3, page.TotalCount);
        Assert.Equal([criticalTask.Id, ticket.Id, lowTask.Id], page.Items.Select(item => item.Id));
        Assert.Equal("WorkTask", page.Items[0].Kind);
        Assert.Equal("Ticket", page.Items[1].Kind);
        Assert.Null(page.Items[1].DueDate);
        Assert.False(page.Items[1].IsOverdue);
        Assert.Equal("Critical", page.Items[0].Priority);
        Assert.Equal("Low", page.Items[2].Priority);
        Assert.DoesNotContain(page.Items, item => item.Id == foreignTask.Id || item.Id == foreignTicket.Id);

        var ticketsOnly = await adminBrowser.GetFromJsonAsync<UnifiedWorkPage>("/api/dashboard/admin/work?kind=ticket");
        Assert.NotNull(ticketsOnly);
        Assert.Equal(1, ticketsOnly.TotalCount);
        Assert.Equal([ticket.Id], ticketsOnly.Items.Select(item => item.Id));
        var tasksOnly = await adminBrowser.GetFromJsonAsync<UnifiedWorkPage>("/api/dashboard/admin/work?kind=task");
        Assert.NotNull(tasksOnly);
        Assert.Equal(2, tasksOnly.TotalCount);

        // Completed assignments are not current work any more.
        await SetTaskStatus(adminBrowser, lowTask.Id, "InProgress");
        await SetTaskStatus(adminBrowser, lowTask.Id, "Completed");
        var after = await adminBrowser.GetFromJsonAsync<UnifiedWorkPage>("/api/dashboard/admin/work");
        Assert.NotNull(after);
        Assert.Equal(2, after.TotalCount);
    }

    [PostgreSqlFact]
    public async Task UnifiedWorkPaginatesThroughTheWholeVisibleDataset()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var admin = await database.CreateUserAsync(AppRoles.Admin);
        var manager = await database.CreateUserAsync(AppRoles.Manager);
        using var adminBrowser = await Browser(database, admin);
        var created = await SeedAssignments(database, admin.Id, manager.Id, 520);
        var total = created.Tickets + created.Tasks;
        Assert.True(total > 500);

        var first = await adminBrowser.GetFromJsonAsync<UnifiedWorkPage>("/api/dashboard/admin/work?page=1&pageSize=100");
        Assert.NotNull(first);
        Assert.Equal(total, first.TotalCount);
        Assert.Equal(100, first.Items.Count);
        var collected = new List<DashboardWorkItem>(first.Items);
        var pages = (total + 99) / 100;
        for (var page = 2; page <= pages; page++)
        {
            var next = await adminBrowser.GetFromJsonAsync<UnifiedWorkPage>($"/api/dashboard/admin/work?page={page}&pageSize=100");
            Assert.NotNull(next);
            Assert.Equal(total, next.TotalCount);
            collected.AddRange(next.Items);
        }
        Assert.Equal(total, collected.Count);
        Assert.Equal(total, collected.Select(item => (item.Kind, item.Id)).Distinct().Count());
        for (var index = 1; index < collected.Count; index++)
            Assert.True(Compare(collected[index - 1], collected[index]) <= 0,
                $"Порядок нарушен на позиции {index}: {collected[index - 1].Kind} {collected[index - 1].Id} и {collected[index].Kind} {collected[index].Id}.");

        // The last page must not repeat the previous page.
        var last = await adminBrowser.GetFromJsonAsync<UnifiedWorkPage>($"/api/dashboard/admin/work?page={pages}&pageSize=100");
        Assert.NotNull(last);
        Assert.Equal(total % 100 == 0 ? 100 : total % 100, last.Items.Count);
        Assert.Equal(collected[^1].Id, last.Items[^1].Id);
    }

    [PostgreSqlFact]
    public async Task UnifiedWorkOrdersCrossKindItemsByDeadline()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var admin = await database.CreateUserAsync(AppRoles.Admin);
        var manager = await database.CreateUserAsync(AppRoles.Manager);
        using var adminBrowser = await Browser(database, admin);
        var shared = await SeedSameIdPair(database, admin.Id, manager.Id);

        var page = await adminBrowser.GetFromJsonAsync<UnifiedWorkPage>("/api/dashboard/admin/work");
        Assert.NotNull(page);
        Assert.Equal(2, page.TotalCount);
        Assert.Equal([shared, shared], page.Items.Select(item => item.Id));
        // The assignment has a deadline and the request has none, so the deadline rule decides; the kind is the last tie-breaker.
        Assert.Equal(["WorkTask", "Ticket"], page.Items.Select(item => item.Kind));
    }

    [PostgreSqlFact]
    public async Task AdminHistoryShowsAllTicketsAndOnlyOwnAssignments()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var admin = await database.CreateUserAsync(AppRoles.Admin);
        var otherAdmin = await database.CreateUserAsync(AppRoles.Admin);
        var manager = await database.CreateUserAsync(AppRoles.Manager);
        var teacher = await database.CreateUserAsync(AppRoles.Teacher);
        using var adminBrowser = await Browser(database, admin);
        using var otherAdminBrowser = await Browser(database, otherAdmin);
        using var managerBrowser = await Browser(database, manager);
        using var teacherBrowser = await Browser(database, teacher);

        var ticket = await CreateTicket(teacherBrowser, TicketInput);
        var ownTask = await CreateTask(managerBrowser, admin.Id, "Normal", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)));
        var foreignTask = await CreateTask(managerBrowser, otherAdmin.Id, "Normal", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)));
        await SetTicketPriority(adminBrowser, ticket.Id, "High");

        var history = await adminBrowser.GetFromJsonAsync<AuditHistoryPage>("/api/dashboard/admin/history");
        Assert.NotNull(history);
        Assert.Equal(3, history.TotalCount); // created ticket, changed priority, created own assignment
        Assert.Contains(history.Items, item => item.Kind == "Ticket" && item.EntityId == ticket.Id && item.EventType == "PriorityChanged");
        Assert.Contains(history.Items, item => item.Kind == "WorkTask" && item.EntityId == ownTask.Id);
        Assert.DoesNotContain(history.Items, item => item.EntityId == foreignTask.Id);
        for (var index = 1; index < history.Items.Count; index++)
            Assert.True(history.Items[index - 1].CreatedAt >= history.Items[index].CreatedAt);

        var foreignHistory = await otherAdminBrowser.GetFromJsonAsync<AuditHistoryPage>("/api/dashboard/admin/history");
        Assert.NotNull(foreignHistory);
        Assert.Contains(foreignHistory.Items, item => item.EntityId == foreignTask.Id);
        Assert.DoesNotContain(foreignHistory.Items, item => item.EntityId == ownTask.Id);

        // Reassignment moves the assignment and its history to the new administrator.
        var detail = await managerBrowser.GetFromJsonAsync<WorkTaskDetail>($"/api/work-tasks/{ownTask.Id}");
        Assert.NotNull(detail);
        using var reassigned = await Send(managerBrowser, HttpMethod.Put, $"/api/work-tasks/{ownTask.Id}/management",
            new { priority = "Normal", dueDate = detail.DueDate.ToString("yyyy-MM-dd"), assignedToId = otherAdmin.Id, version = detail.Version });
        Assert.Equal(HttpStatusCode.OK, reassigned.StatusCode);
        var afterMove = await adminBrowser.GetFromJsonAsync<AuditHistoryPage>("/api/dashboard/admin/history");
        Assert.NotNull(afterMove);
        Assert.DoesNotContain(afterMove.Items, item => item.EntityId == ownTask.Id);
        var afterMoveOther = await otherAdminBrowser.GetFromJsonAsync<AuditHistoryPage>("/api/dashboard/admin/history");
        Assert.NotNull(afterMoveOther);
        Assert.Contains(afterMoveOther.Items, item => item.EntityId == ownTask.Id);
    }

    [PostgreSqlFact]
    public async Task ManagerPanelCountsOnlyOwnCreatedAssignments()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var manager = await database.CreateUserAsync(AppRoles.Manager);
        var otherManager = await database.CreateUserAsync(AppRoles.Manager);
        var admin = await database.CreateUserAsync(AppRoles.Admin);
        using var managerBrowser = await Browser(database, manager);
        using var otherManagerBrowser = await Browser(database, otherManager);
        using var adminBrowser = await Browser(database, admin);
        var active = await CreateTask(managerBrowser, admin.Id, "Critical", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1)));
        var normal = await CreateTask(managerBrowser, admin.Id, "Normal", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)));
        var completed = await CreateTask(managerBrowser, admin.Id, "Low", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)));
        await SetTaskStatus(adminBrowser, completed.Id, "InProgress");
        await SetTaskStatus(adminBrowser, completed.Id, "Completed");
        await CreateTask(otherManagerBrowser, admin.Id, "High", DateOnly.FromDateTime(DateTime.UtcNow));

        var panel = await managerBrowser.GetFromJsonAsync<ManagerDashboard>("/api/dashboard/manager");
        Assert.NotNull(panel);
        Assert.Equal(2, panel.ActiveTasks);
        Assert.Equal(1, panel.OverdueTasks);
        Assert.Equal(1, panel.CompletedTasks);
        Assert.Equal(3, panel.TotalTasks);
        Assert.Equal(["Critical", "High", "Normal", "Low"], panel.PriorityDistribution.Select(item => item.Priority));
        Assert.Equal([1, 0, 1, 0], panel.PriorityDistribution.Select(item => item.Count));
        Assert.Equal([active.Id, normal.Id], panel.UrgentTasks.Select(item => item.Id));

        var other = await otherManagerBrowser.GetFromJsonAsync<ManagerDashboard>("/api/dashboard/manager");
        Assert.NotNull(other);
        Assert.Equal(1, other.ActiveTasks);
        Assert.Equal(1, other.TotalTasks);
        Assert.DoesNotContain(other.UrgentTasks, item => item.Id == active.Id);
    }

    [PostgreSqlFact]
    public async Task TeacherPanelShowsOwnTicketsEvenWithAdditionalRoles()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var teacher = await database.CreateUserAsync(AppRoles.Teacher, AppRoles.Admin);
        var otherTeacher = await database.CreateUserAsync(AppRoles.Teacher);
        var admin = await database.CreateUserAsync(AppRoles.Admin);
        using var teacherBrowser = await Browser(database, teacher);
        using var otherTeacherBrowser = await Browser(database, otherTeacher);
        using var adminBrowser = await Browser(database, admin);
        var mine = await CreateTicket(teacherBrowser, TicketInput);
        var foreign = await CreateTicket(otherTeacherBrowser, TicketInput);
        await SetTicketStatus(adminBrowser, foreign.Id, "InProgress");
        await SetTicketStatus(adminBrowser, foreign.Id, "Closed");

        var panel = await teacherBrowser.GetFromJsonAsync<TeacherDashboard>("/api/dashboard/teacher");
        Assert.NotNull(panel);
        Assert.Equal(1, panel.OpenTickets);
        Assert.Equal(1, panel.TotalTickets);
        Assert.Equal([mine.Id], panel.OpenTicketsList.Select(item => item.Id));
        // The recent list contains only own status changes; the own request was never status-changed.
        Assert.All(panel.RecentStatusChanges, change => Assert.Equal(mine.Id, change.TicketId));
        Assert.Empty(panel.RecentStatusChanges);

        // The administrator panel of the same account still covers every ticket of the school: the closed one is not active.
        var adminPanel = await teacherBrowser.GetFromJsonAsync<AdminDashboard>("/api/dashboard/admin");
        Assert.NotNull(adminPanel);
        Assert.Equal(1, adminPanel.ActiveTickets);
        Assert.Equal(1, adminPanel.NewTickets);
    }

    [PostgreSqlFact]
    public async Task TeacherPanelListsTheLastOwnStatusChanges()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var teacher = await database.CreateUserAsync(AppRoles.Teacher);
        var admin = await database.CreateUserAsync(AppRoles.Admin);
        using var teacherBrowser = await Browser(database, teacher);
        using var adminBrowser = await Browser(database, admin);
        var ticket = await CreateTicket(teacherBrowser, TicketInput);
        await SetTicketStatus(adminBrowser, ticket.Id, "InProgress");
        await SetTicketStatus(adminBrowser, ticket.Id, "Resolved");

        var panel = await teacherBrowser.GetFromJsonAsync<TeacherDashboard>("/api/dashboard/teacher");
        Assert.NotNull(panel);
        Assert.Equal(2, panel.RecentStatusChanges.Count);
        Assert.Equal("StatusChanged", panel.RecentStatusChanges[0].EventType);
        Assert.Equal("InProgress", panel.RecentStatusChanges[0].OldStatus);
        Assert.Equal("Resolved", panel.RecentStatusChanges[0].NewStatus);
        Assert.Equal(ticket.Number, panel.RecentStatusChanges[0].TicketNumber);
    }

    [PostgreSqlFact]
    public async Task DashboardRejectsInvalidPaginationAndFilters()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var admin = await database.CreateUserAsync(AppRoles.Admin);
        using var client = await Browser(database, admin);
        foreach (var path in new[]
        {
            "/api/dashboard/admin/work?page=0", "/api/dashboard/admin/work?pageSize=101", "/api/dashboard/admin/work?kind=other",
            "/api/dashboard/admin/history?page=0", "/api/dashboard/admin/history?pageSize=0"
        })
        {
            using var response = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
        }
    }

    [PostgreSqlFact]
    public async Task PasswordChangeAndDisabledAccountKeepTheDashboardClosed()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var admin = await database.CreateUserAsync(AppRoles.Admin);
        var teacher = await database.CreateUserAsync(AppRoles.Teacher);
        using var adminBrowser = await Browser(database, admin);
        using var teacherBrowser = await Browser(database, teacher);
        using var response = await teacherBrowser.GetAsync("/api/dashboard/teacher");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var blocked = await database.CreateUserAsync(AppRoles.Teacher);
        using var blockedBrowser = await Browser(database, blocked);
        await using (var scope = database.Factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = await users.FindByIdAsync(blocked.Id.ToString());
            Assert.NotNull(user);
            user.MustChangePassword = true;
            Assert.True((await users.UpdateAsync(user)).Succeeded);
        }
        using var required = await blockedBrowser.GetAsync("/api/dashboard/teacher");
        Assert.Equal(HttpStatusCode.Forbidden, required.StatusCode);
        using var problem = JsonDocument.Parse(await required.Content.ReadAsStringAsync());
        Assert.Equal("password_change_required", problem.RootElement.GetProperty("code").GetString());

        await using (var scope = database.Factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = await users.FindByIdAsync(teacher.Id.ToString());
            Assert.NotNull(user);
            user.IsActive = false;
            Assert.True((await users.UpdateAsync(user)).Succeeded);
        }
        using var disabled = await teacherBrowser.GetAsync("/api/dashboard/teacher");
        Assert.Equal(HttpStatusCode.Unauthorized, disabled.StatusCode);
        using var stillFine = await adminBrowser.GetAsync("/api/dashboard/admin");
        Assert.Equal(HttpStatusCode.OK, stillFine.StatusCode);
    }

    [PostgreSqlFact]
    public async Task UrgentRecordsCoverUnassignedCriticalTicketsAndOwnOverdueAssignments()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var admin = await database.CreateUserAsync(AppRoles.Admin);
        var otherAdmin = await database.CreateUserAsync(AppRoles.Admin);
        var manager = await database.CreateUserAsync(AppRoles.Manager);
        var teacher = await database.CreateUserAsync(AppRoles.Teacher);
        using var adminBrowser = await Browser(database, admin);
        using var managerBrowser = await Browser(database, manager);
        using var teacherBrowser = await Browser(database, teacher);

        // An unassigned critical request of the school and a critical request of another administrator.
        var unassigned = await CreateTicket(teacherBrowser, TicketInput);
        await SetTicketPriority(adminBrowser, unassigned.Id, "Critical");
        var foreignTicket = await CreateTicket(teacherBrowser, TicketInput);
        await SetTicketPriority(adminBrowser, foreignTicket.Id, "Critical");
        await AssignTicket(adminBrowser, foreignTicket.Id, otherAdmin.Id);
        // An ordinary request is neither critical nor urgent.
        var ordinary = await CreateTicket(teacherBrowser, TicketInput);
        // An own overdue assignment of an ordinary priority is urgent as well.
        var overdue = await CreateTask(managerBrowser, admin.Id, "Normal", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-2)));
        // An own active critical assignment is urgent and counted as critical.
        var ownCritical = await CreateTask(managerBrowser, admin.Id, "Critical", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)));
        // A foreign assignment never appears in the panel of another administrator.
        var foreignTask = await CreateTask(managerBrowser, otherAdmin.Id, "Critical", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-2)));
        // A completed and a cancelled assignment are not active work any more.
        var completed = await CreateTask(managerBrowser, admin.Id, "Critical", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-2)));
        await SetTaskStatus(adminBrowser, completed.Id, "InProgress");
        await SetTaskStatus(adminBrowser, completed.Id, "Completed");
        var cancelled = await CreateTask(managerBrowser, admin.Id, "Critical", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-2)));
        await CancelTask(managerBrowser, cancelled.Id);

        var panel = await adminBrowser.GetFromJsonAsync<AdminDashboard>("/api/dashboard/admin");
        Assert.NotNull(panel);
        var urgent = panel.UrgentItems.Select(item => item.Id).ToList();
        Assert.Contains(unassigned.Id, urgent);
        Assert.Contains(foreignTicket.Id, urgent);
        Assert.Contains(overdue.Id, urgent);
        Assert.Contains(ownCritical.Id, urgent);
        Assert.DoesNotContain(ordinary.Id, urgent);
        Assert.DoesNotContain(foreignTask.Id, urgent);
        Assert.DoesNotContain(completed.Id, urgent);
        Assert.DoesNotContain(cancelled.Id, urgent);
        // The counters keep their own scope: critical requests of the school and the own critical assignments.
        Assert.Equal(2, panel.CriticalTickets);
        Assert.Equal(1, panel.CriticalTasks);
        Assert.Equal(1, panel.OverdueTasks);
        // The unified list stays limited to the own active assignments.
        var work = await adminBrowser.GetFromJsonAsync<UnifiedWorkPage>("/api/dashboard/admin/work");
        Assert.NotNull(work);
        // The set is compared in both directions: the order of the list depends on the priority and the deadline.
        Assert.Equal(new[] { ownCritical.Id, overdue.Id }.Order(), work.Items.Select(item => item.Id).Order());
    }

    [PostgreSqlFact]
    public async Task AuditHistoryPaginatesStableWhenEventsShareTheTimestamp()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var admin = await database.CreateUserAsync(AppRoles.Admin);
        var manager = await database.CreateUserAsync(AppRoles.Manager);
        using var adminBrowser = await Browser(database, admin);
        using var managerBrowser = await Browser(database, manager);
        var task = await CreateTask(managerBrowser, admin.Id, "Normal", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)));
        var (createdEvent, events) = await SeedHistoryEvents(database, task.Id, manager.Id, 30);

        var pageSize = 20;
        var collected = new List<Guid>();
        for (var page = 1; page <= 2; page++)
        {
            var response = await adminBrowser.GetFromJsonAsync<AuditHistoryPage>($"/api/dashboard/admin/history?page={page}&pageSize={pageSize}");
            Assert.NotNull(response);
            Assert.Equal(31, response.TotalCount);
            Assert.All(response.Items, item => Assert.Equal("WorkTask", item.Kind));
            collected.AddRange(response.Items.Select(item => item.EventId));
        }
        // Every event is delivered exactly once and the order of the same timestamp is stable.
        Assert.Equal(31, collected.Count);
        Assert.Equal(31, collected.Distinct().Count());
        // The creation event of the assignment is the newest one and opens the history.
        Assert.Equal(createdEvent, collected[0]);
        var expected = events.OrderByDescending(id => id).ToList();
        for (var index = 1; index < collected.Count; index++)
            Assert.Equal(expected[index - 1], collected[index]);
    }

    [PostgreSqlFact]
    public async Task MultiRoleUserKeepsTheScopeOfEveryPanel()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var all = await database.CreateUserAsync(AppRoles.Admin, AppRoles.Manager, AppRoles.Teacher);
        var otherAdmin = await database.CreateUserAsync(AppRoles.Admin);
        var otherManager = await database.CreateUserAsync(AppRoles.Manager);
        var otherTeacher = await database.CreateUserAsync(AppRoles.Teacher);
        using var browser = await Browser(database, all);
        using var otherAdminBrowser = await Browser(database, otherAdmin);
        using var otherManagerBrowser = await Browser(database, otherManager);
        using var otherTeacherBrowser = await Browser(database, otherTeacher);

        var ownTicket = await CreateTicket(browser, TicketInput);
        var foreignTicket = await CreateTicket(otherTeacherBrowser, TicketInput);
        var ownTask = await CreateTask(browser, all.Id, "Critical", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1)));
        var foreignTask = await CreateTask(otherManagerBrowser, otherAdmin.Id, "Critical", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1)));

        // The administrator panel covers every request and only the own assignments.
        var adminPanel = await browser.GetFromJsonAsync<AdminDashboard>("/api/dashboard/admin");
        Assert.NotNull(adminPanel);
        Assert.Equal(2, adminPanel.ActiveTickets);
        Assert.Equal(1, adminPanel.ActiveTasks);
        Assert.Equal([ownTask.Id], adminPanel.UrgentItems.Select(item => item.Id));
        Assert.DoesNotContain(foreignTask.Id, adminPanel.UrgentItems.Select(item => item.Id));

        // The manager panel counts only the own created assignments.
        var managerPanel = await browser.GetFromJsonAsync<ManagerDashboard>("/api/dashboard/manager");
        Assert.NotNull(managerPanel);
        Assert.Equal(1, managerPanel.TotalTasks);
        Assert.Equal([ownTask.Id], managerPanel.UrgentTasks.Select(item => item.Id));

        // The teacher panel shows only the own requests even with the administrator role.
        var teacherPanel = await browser.GetFromJsonAsync<TeacherDashboard>("/api/dashboard/teacher");
        Assert.NotNull(teacherPanel);
        Assert.Equal(1, teacherPanel.TotalTickets);
        Assert.Equal([ownTicket.Id], teacherPanel.OpenTicketsList.Select(item => item.Id));
        Assert.DoesNotContain(foreignTicket.Id, teacherPanel.OpenTicketsList.Select(item => item.Id));
    }

    [PostgreSqlFact]
    public async Task SchoolDayBoundaryKeepsDueTodayUnpaidAndFinishedWorkInactive()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var admin = await database.CreateUserAsync(AppRoles.Admin);
        var manager = await database.CreateUserAsync(AppRoles.Manager);
        var teacher = await database.CreateUserAsync(AppRoles.Teacher);
        using var adminBrowser = await Browser(database, admin);
        using var managerBrowser = await Browser(database, manager);
        using var teacherBrowser = await Browser(database, teacher);
        var schoolZone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Yekaterinburg");
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, schoolZone).Date);

        var dueToday = await CreateTask(managerBrowser, admin.Id, "High", today);
        var dueYesterday = await CreateTask(managerBrowser, admin.Id, "High", today.AddDays(-1));
        var waiting = await CreateTicket(teacherBrowser, TicketInput);
        await SetTicketStatus(adminBrowser, waiting.Id, "Waiting");
        var resolved = await CreateTicket(teacherBrowser, TicketInput);
        await SetTicketStatus(adminBrowser, resolved.Id, "Resolved");

        var panel = await adminBrowser.GetFromJsonAsync<AdminDashboard>("/api/dashboard/admin");
        Assert.NotNull(panel);
        // Only the earlier deadline is overdue; the deadline of today is not.
        Assert.Equal(1, panel.OverdueTasks);
        Assert.Equal(2, panel.ActiveTasks);
        // The waiting request is active, the resolved one is not.
        Assert.Equal(1, panel.ActiveTickets);
        Assert.Equal(0, panel.NewTickets);
        Assert.Equal(0, panel.InProgressTickets);

        var managerPanel = await managerBrowser.GetFromJsonAsync<ManagerDashboard>("/api/dashboard/manager");
        Assert.NotNull(managerPanel);
        Assert.Equal(2, managerPanel.ActiveTasks);
        Assert.Equal(1, managerPanel.OverdueTasks);
        Assert.Equal(0, managerPanel.CompletedTasks);
        // The list of the manager shows the own active assignments ordered by the deadline.
        Assert.Equal([dueYesterday.Id, dueToday.Id], managerPanel.UrgentTasks.Select(item => item.Id));
    }

    [PostgreSqlFact]
    public async Task FixedSchoolClockKeepsTheDeadlineOfTodayUnpaidAcrossTheMidnightCrossing()
    {
        // 20:30 UTC is already the next calendar day in the school zone Asia/Yekaterinburg (+05:00).
        var instant = new DateTime(2026, 11, 15, 20, 30, 0, DateTimeKind.Utc);
        await using var database = await AuthenticationTestDatabase.CreateAsync(instant);
        var admin = await database.CreateUserAsync(AppRoles.Admin);
        var manager = await database.CreateUserAsync(AppRoles.Manager);
        using var adminBrowser = await Browser(database, admin);
        using var managerBrowser = await Browser(database, manager);
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Yekaterinburg");
        var schoolToday = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(instant, zone).Date);
        Assert.Equal(new DateOnly(2026, 11, 16), schoolToday);
        Assert.NotEqual(DateOnly.FromDateTime(instant), schoolToday);

        var dueToday = await CreateTask(managerBrowser, admin.Id, "High", schoolToday);
        var dueYesterday = await CreateTask(managerBrowser, admin.Id, "High", schoolToday.AddDays(-1));

        var panel = await adminBrowser.GetFromJsonAsync<AdminDashboard>("/api/dashboard/admin");
        Assert.NotNull(panel);
        // Only the earlier deadline is overdue; the deadline of the school day is not.
        Assert.Equal(1, panel.OverdueTasks);
        Assert.Equal(2, panel.ActiveTasks);
        var managerPanel = await managerBrowser.GetFromJsonAsync<ManagerDashboard>("/api/dashboard/manager");
        Assert.NotNull(managerPanel);
        Assert.Equal(1, managerPanel.OverdueTasks);
        Assert.Equal([dueYesterday.Id, dueToday.Id], managerPanel.UrgentTasks.Select(item => item.Id));
    }

    private static async Task<(int Tickets, int Tasks)> SeedAssignments(AuthenticationTestDatabase database, Guid adminId, Guid managerId, int count)
    {
        using var scope = database.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var created = DateTime.UtcNow.AddDays(-10);
        var tickets = new List<Ticket>();
        for (var index = 0; index < count; index++)
        {
            var ticket = Ticket.Create(NumberOffset + index + 1, $"Заявка {index}", "Описание", TicketCategory.Other, adminId);
            db.Entry(ticket).Property("AssignedToId").CurrentValue = adminId;
            db.Entry(ticket).Property("CreatedAt").CurrentValue = created.AddSeconds(index);
            tickets.Add(ticket);
        }
        var priorities = new[] { SchoolCRM.Domain.Tasks.TaskPriority.Critical, SchoolCRM.Domain.Tasks.TaskPriority.High,
            SchoolCRM.Domain.Tasks.TaskPriority.Normal, SchoolCRM.Domain.Tasks.TaskPriority.Low };
        var tasks = new List<WorkTaskEntity>();
        for (var index = 0; index < count; index++)
        {
            var task = WorkTaskEntity.Create($"Поручение {index}", null, managerId, adminId, priorities[index % priorities.Length],
                DateOnly.FromDateTime(DateTime.UtcNow.AddDays(index % 40)));
            db.Entry(task).Property("CreatedAt").CurrentValue = created.AddSeconds(index);
            tasks.Add(task);
        }
        db.Tickets.AddRange(tickets);
        db.WorkTasks.AddRange(tasks);
        await db.SaveChangesAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT setval('\"TicketNumbers\"', {0}, true)", NumberOffset + count);
        return (tickets.Count, tasks.Count);
    }

    private static async Task<Guid> SeedSameIdPair(AuthenticationTestDatabase database, Guid adminId, Guid managerId)
    {
        var shared = Guid.NewGuid();
        using var scope = database.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stamp = DateTime.UtcNow.AddMinutes(-5);
        var ticket = Ticket.Create(NumberOffset + 1, "Заявка и поручение с одинаковым идентификатором", "Описание", TicketCategory.Other, adminId);
        db.Entry(ticket).Property("Id").CurrentValue = shared;
        db.Entry(ticket).Property("AssignedToId").CurrentValue = adminId;
        db.Entry(ticket).Property("CreatedAt").CurrentValue = stamp;
        var task = WorkTaskEntity.Create("Поручение и заявка с одинаковым идентификатором", null, managerId, adminId,
            SchoolCRM.Domain.Tasks.TaskPriority.Normal, DateOnly.FromDateTime(DateTime.UtcNow));
        db.Entry(task).Property("Id").CurrentValue = shared;
        db.Entry(task).Property("CreatedAt").CurrentValue = stamp;
        db.Tickets.Add(ticket);
        db.WorkTasks.Add(task);
        await db.SaveChangesAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT setval('\"TicketNumbers\"', {0}, true)", NumberOffset + 1);
        return shared;
    }

    private static int PriorityRank(string priority) => priority switch
    {
        "Critical" => 0,
        "High" => 1,
        "Normal" => 2,
        _ => 3
    };

    // The same order as the server: priority, earliest deadline (requests without a deadline last), newest first.
    private static int Compare(DashboardWorkItem left, DashboardWorkItem right)
    {
        var byRank = PriorityRank(left.Priority).CompareTo(PriorityRank(right.Priority));
        if (byRank != 0) return byRank;
        var byDueKind = (left.DueDate == null ? 1 : 0).CompareTo(right.DueDate == null ? 1 : 0);
        if (byDueKind != 0) return byDueKind;
        var byDue = (left.DueDate ?? DateOnly.MinValue).CompareTo(right.DueDate ?? DateOnly.MinValue);
        if (byDue != 0) return byDue;
        var byCreated = right.CreatedAt.CompareTo(left.CreatedAt);
        if (byCreated != 0) return byCreated;
        var byId = right.Id.CompareTo(left.Id);
        return byId != 0 ? byId : string.CompareOrdinal(left.Kind, right.Kind);
    }

    private static async Task<HttpClient> Browser(AuthenticationTestDatabase database, TestAccount account)
    {
        var client = database.Factory.CreateBrowser();
        (await LoginAsync(client, account)).EnsureSuccessStatusCode();
        return client;
    }

    private static async Task<TicketCreatedResponse> CreateTicket(HttpClient client, CreateTicketRequest input)
    {
        using var response = await Send(client, HttpMethod.Post, "/api/tickets", input);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<TicketCreatedResponse>())!;
    }

    private static async Task<WorkTaskDetail> CreateTask(HttpClient client, Guid assignee, string priority, DateOnly dueDate)
    {
        using var response = await Send(client, HttpMethod.Post, "/api/work-tasks",
            new { title = "Проверить сеть", description = "Описание", assignedToId = assignee, priority, dueDate = dueDate.ToString("yyyy-MM-dd"), equipmentId = (Guid?)null });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<WorkTaskDetail>())!;
    }

    private static async Task AssignTicket(HttpClient admin, Guid ticketId, Guid assignee)
    {
        var detail = await admin.GetFromJsonAsync<TicketResponse>($"/api/tickets/{ticketId}");
        Assert.NotNull(detail);
        using var response = await Send(admin, HttpMethod.Put, $"/api/tickets/{ticketId}/assignee",
            new { assignedToId = assignee, version = detail.Version });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task SetTicketStatus(HttpClient admin, Guid ticketId, string status)
    {
        var detail = await admin.GetFromJsonAsync<TicketResponse>($"/api/tickets/{ticketId}");
        Assert.NotNull(detail);
        using var response = await Send(admin, HttpMethod.Put, $"/api/tickets/{ticketId}/status", new { status, version = detail.Version });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task SetTicketPriority(HttpClient admin, Guid ticketId, string priority)
    {
        var detail = await admin.GetFromJsonAsync<TicketResponse>($"/api/tickets/{ticketId}");
        Assert.NotNull(detail);
        using var response = await Send(admin, HttpMethod.Put, $"/api/tickets/{ticketId}/priority", new { priority, version = detail.Version });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task CancelTask(HttpClient manager, Guid taskId)
    {
        var detail = await manager.GetFromJsonAsync<WorkTaskDetail>($"/api/work-tasks/{taskId}");
        Assert.NotNull(detail);
        using var response = await Send(manager, HttpMethod.Post, $"/api/work-tasks/{taskId}/cancel", new { version = detail.Version });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // Several events of one record share the same timestamp: the fixture reproduces this exactly.
    private static async Task<(Guid Created, List<Guid> Events)> SeedHistoryEvents(AuthenticationTestDatabase database, Guid taskId, Guid actorId, int count)
    {
        using var scope = database.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stamp = DateTime.UtcNow.AddHours(-1);
        for (var index = 0; index < count; index++)
            db.TaskHistoryEntries.Add(TaskHistoryEntry.StatusChanged(taskId, actorId, TaskStatus.New, TaskStatus.InProgress, stamp)!);
        await db.SaveChangesAsync();
        var created = await db.TaskHistoryEntries.AsNoTracking()
            .Where(h => h.TaskId == taskId && h.EventType == TaskHistoryEventType.Created)
            .Select(h => h.Id).SingleAsync();
        var events = await db.TaskHistoryEntries.AsNoTracking()
            .Where(h => h.TaskId == taskId && h.EventType == TaskHistoryEventType.StatusChanged)
            .Select(h => h.Id).ToListAsync();
        return (created, events);
    }

    private static async Task SetTaskStatus(HttpClient admin, Guid taskId, string status)
    {
        var detail = await admin.GetFromJsonAsync<WorkTaskDetail>($"/api/work-tasks/{taskId}");
        Assert.NotNull(detail);
        using var response = await Send(admin, HttpMethod.Put, $"/api/work-tasks/{taskId}/status", new { status, version = detail.Version });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task<HttpResponseMessage> Send(HttpClient client, HttpMethod method, string path, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null) request.Content = JsonContent.Create(body);
        var csrf = await GetCsrfAsync(client);
        request.Headers.Add(csrf.HeaderName, csrf.RequestToken);
        return await client.SendAsync(request);
    }
}
