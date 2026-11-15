using Microsoft.EntityFrameworkCore;
using SchoolCRM.Application.Dashboard;
using SchoolCRM.Application.Tasks;
using SchoolCRM.Infrastructure.Persistence;
using TaskPriority = SchoolCRM.Domain.Tasks.TaskPriority;
using TaskStatus = SchoolCRM.Domain.Tasks.TaskStatus;
using TicketHistoryEventType = SchoolCRM.Domain.Tickets.TicketHistoryEventType;
using TicketPriority = SchoolCRM.Domain.Tickets.TicketPriority;
using TicketStatus = SchoolCRM.Domain.Tickets.TicketStatus;

namespace SchoolCRM.Infrastructure.Dashboard;

// The dashboard reads the existing Tickets and Tasks modules. Every panel keeps the access rules of the
// corresponding module: an administrator sees all tickets but only the assignments addressed to them,
// a manager sees only the assignments they created, a teacher only their own tickets.
public sealed class DashboardService(AppDbContext db, SchoolCalendar calendar) : IDashboardService
{
    private static readonly TicketStatus[] ActiveTicketStatuses =
        [TicketStatus.New, TicketStatus.InProgress, TicketStatus.Waiting];
    private static readonly TaskStatus[] ActiveTaskStatuses =
        [TaskStatus.New, TaskStatus.InProgress, TaskStatus.Blocked];

    public async Task<AdminDashboard> AdminAsync(Guid adminId, CancellationToken token)
    {
        // The school day is frozen once per request so that all counters of one panel agree.
        var today = calendar.Today;

        var ticketGroups = await db.Tickets.AsNoTracking()
            .GroupBy(t => new { t.Status, t.Priority })
            .Select(g => new { g.Key.Status, g.Key.Priority, Count = g.Count() })
            .ToListAsync(token);
        var newTickets = 0;
        var inProgressTickets = 0;
        var activeTickets = 0;
        var criticalTickets = 0;
        foreach (var group in ticketGroups)
        {
            var active = group.Status is TicketStatus.New or TicketStatus.InProgress or TicketStatus.Waiting;
            if (!active) continue;
            activeTickets += group.Count;
            if (group.Status == TicketStatus.New) newTickets += group.Count;
            if (group.Status == TicketStatus.InProgress) inProgressTickets += group.Count;
            if (group.Priority == TicketPriority.Critical) criticalTickets += group.Count;
        }

        var taskGroups = await db.WorkTasks.AsNoTracking()
            .Where(t => t.AssignedToId == adminId)
            .GroupBy(t => new { t.Status, t.Priority })
            .Select(g => new { g.Key.Status, g.Key.Priority, Count = g.Count() })
            .ToListAsync(token);
        var activeTasks = 0;
        var criticalTasks = 0;
        foreach (var group in taskGroups)
        {
            if (group.Status is not (TaskStatus.New or TaskStatus.InProgress or TaskStatus.Blocked)) continue;
            activeTasks += group.Count;
            if (group.Priority == TaskPriority.Critical) criticalTasks += group.Count;
        }
        var overdueTasks = await db.WorkTasks.AsNoTracking()
            .Where(t => t.AssignedToId == adminId && ActiveTaskStatuses.Contains(t.Status) && t.DueDate < today)
            .CountAsync(token);

        var recentTickets = await (from t in db.Tickets.AsNoTracking()
            join author in db.Users.AsNoTracking() on t.CreatedById equals author.Id
            orderby t.CreatedAt descending, t.Id descending
            select new DashboardTicketItem(t.Id, t.Number, t.Title, t.Status.ToString(), t.Priority.ToString(),
                t.CreatedAt, author.DisplayName)).Take(10).ToListAsync(token);

        // The card shows the urgent records the administrator may act on: every active critical request of the
        // school and the own active assignments that are critical or overdue. The bounded list is the top ten.
        var (urgentTicketRows, urgentTaskRows) = UrgentSides(adminId, today);
        var urgentItems = await Ordered(urgentTicketRows.Concat(urgentTaskRows)).Take(10).ToListAsync(token);

        return new(newTickets, inProgressTickets, activeTickets, activeTasks, overdueTasks, criticalTickets,
            criticalTasks, recentTickets, urgentItems.Select(row => ToItem(row, today)).ToList());
    }

    public async Task<UnifiedWorkPage> AdminWorkAsync(Guid adminId, DashboardWorkQuery query, CancellationToken token)
    {
        var today = calendar.Today;
        var (ticketRows, taskRows) = WorkSides(adminId, criticalOnly: false);
        var rows = query.KindFilter switch
        {
            "ticket" => ticketRows,
            "task" => taskRows,
            _ => ticketRows.Concat(taskRows)
        };
        var total = 0;
        if (query.KindFilter != "task") total += await ticketRows.CountAsync(token);
        if (query.KindFilter != "ticket") total += await taskRows.CountAsync(token);
        var items = await Ordered(rows).Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToListAsync(token);
        return new(items.Select(row => ToItem(row, today)).ToList(), query.Page, query.PageSize, total);
    }

    public async Task<AuditHistoryPage> AdminHistoryAsync(Guid adminId, DashboardHistoryQuery query, CancellationToken token)
    {
        var (ticketEvents, taskEvents) = AuditSides(adminId);
        var total = await ticketEvents.CountAsync(token) + await taskEvents.CountAsync(token);
        var rows = await ticketEvents.Concat(taskEvents)
            .OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.EventId).ThenBy(r => r.Kind)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToListAsync(token);
        var items = rows.Select(row => new DashboardAuditItem(DashboardKinds.Name(row.Kind), row.EventId, row.EntityId,
            row.Reference, row.Title, row.EventType, row.CreatedAt, row.ActorName, row.OldStatus, row.NewStatus,
            row.OldPriority, row.NewPriority, row.OldDueDate, row.NewDueDate)).ToList();
        return new(items, query.Page, query.PageSize, total);
    }

    public async Task<ManagerDashboard> ManagerAsync(Guid managerId, CancellationToken token)
    {
        var today = calendar.Today;
        var groups = await db.WorkTasks.AsNoTracking()
            .Where(t => t.CreatedById == managerId)
            .GroupBy(t => new { t.Status, t.Priority })
            .Select(g => new { g.Key.Status, g.Key.Priority, Count = g.Count() })
            .ToListAsync(token);
        var activeTasks = 0;
        var completedTasks = 0;
        var totalTasks = 0;
        var distribution = new Dictionary<int, int> { [0] = 0, [1] = 0, [2] = 0, [3] = 0 };
        foreach (var group in groups)
        {
            totalTasks += group.Count;
            if (group.Status == TaskStatus.Completed) { completedTasks += group.Count; continue; }
            if (group.Status is not (TaskStatus.New or TaskStatus.InProgress or TaskStatus.Blocked)) continue;
            activeTasks += group.Count;
            var rank = TaskPriorityRank(group.Priority);
            distribution[rank] += group.Count;
        }
        var overdueTasks = await db.WorkTasks.AsNoTracking()
            .Where(t => t.CreatedById == managerId && ActiveTaskStatuses.Contains(t.Status) && t.DueDate < today)
            .CountAsync(token);
        var urgent = await Ordered(ManagerTasks(managerId)).Take(10).ToListAsync(token);
        var priorities = distribution.OrderBy(entry => entry.Key)
            .Select(entry => new DashboardPriorityCount(DashboardKinds.PriorityName(entry.Key), entry.Value)).ToList();
        return new(activeTasks, overdueTasks, completedTasks, totalTasks, priorities,
            urgent.Select(row => ToItem(row, today)).ToList());
    }

    public async Task<TeacherDashboard> TeacherAsync(Guid teacherId, CancellationToken token)
    {
        var groups = await db.Tickets.AsNoTracking()
            .Where(t => t.CreatedById == teacherId)
            .GroupBy(t => t.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(token);
        var openTickets = 0;
        var totalTickets = 0;
        foreach (var group in groups)
        {
            totalTickets += group.Count;
            if (group.Status is TicketStatus.New or TicketStatus.InProgress or TicketStatus.Waiting)
                openTickets += group.Count;
        }
        var openList = await (from t in db.Tickets.AsNoTracking()
            join author in db.Users.AsNoTracking() on t.CreatedById equals author.Id
            where t.CreatedById == teacherId && ActiveTicketStatuses.Contains(t.Status)
            orderby t.CreatedAt descending, t.Id descending
            select new DashboardTicketItem(t.Id, t.Number, t.Title, t.Status.ToString(), t.Priority.ToString(),
                t.CreatedAt, author.DisplayName)).Take(10).ToListAsync(token);
        var statusChanges = await (from h in db.TicketHistoryEntries.AsNoTracking()
            join t in db.Tickets.AsNoTracking() on h.TicketId equals t.Id
            join actor in db.Users.AsNoTracking() on h.ActorId equals actor.Id
            where t.CreatedById == teacherId
                && (h.EventType == TicketHistoryEventType.StatusChanged
                    || h.EventType == TicketHistoryEventType.Closed)
            orderby h.CreatedAt descending, h.Id descending
            select new DashboardTicketStatusChange(h.Id, h.TicketId, t.Number, t.Title, h.EventType.ToString(),
                h.OldStatus == null ? null : h.OldStatus.ToString(),
                h.NewStatus == null ? null : h.NewStatus.ToString(), h.CreatedAt, actor.DisplayName))
            .Take(10).ToListAsync(token);
        return new(openTickets, totalTickets, openList, statusChanges);
    }

    // The two sides of the unified work list. Both keep the "assigned to the current administrator" rule.
    internal (IQueryable<DashboardWorkRow> Tickets, IQueryable<DashboardWorkRow> Tasks) WorkSides(Guid adminId, bool criticalOnly)
    {
        var tickets = db.Tickets.AsNoTracking()
            .Where(t => t.AssignedToId == adminId && ActiveTicketStatuses.Contains(t.Status));
        if (criticalOnly) tickets = tickets.Where(t => t.Priority == TicketPriority.Critical);
        var tasks = db.WorkTasks.AsNoTracking()
            .Where(t => t.AssignedToId == adminId && ActiveTaskStatuses.Contains(t.Status));
        if (criticalOnly) tasks = tasks.Where(t => t.Priority == TaskPriority.Critical);
        return (tickets.Select(t => new DashboardWorkRow
        {
            Kind = DashboardKinds.Ticket,
            Id = t.Id,
            Title = t.Title,
            Reference = t.Number,
            PriorityRank = t.Priority == TicketPriority.Critical ? 0 : t.Priority == TicketPriority.High ? 1
                : t.Priority == TicketPriority.Normal ? 2 : 3,
            Status = t.Status == TicketStatus.New ? "New" : t.Status == TicketStatus.InProgress ? "InProgress" : "Waiting",
            DueDate = null,
            CreatedAt = t.CreatedAt
        }), tasks.Select(t => new DashboardWorkRow
        {
            Kind = DashboardKinds.Task,
            Id = t.Id,
            Title = t.Title,
            Reference = null,
            PriorityRank = t.Priority == TaskPriority.Critical ? 0 : t.Priority == TaskPriority.High ? 1
                : t.Priority == TaskPriority.Normal ? 2 : 3,
            Status = t.Status == TaskStatus.New ? "New" : t.Status == TaskStatus.InProgress ? "InProgress" : "Blocked",
            DueDate = t.DueDate,
            CreatedAt = t.CreatedAt
        }));
    }

    // The urgent card: every active critical request (the administrator may read all tickets) and the own
    // active assignments that are critical or overdue. Foreign assignments never appear here.
    private (IQueryable<DashboardWorkRow> Tickets, IQueryable<DashboardWorkRow> Tasks) UrgentSides(Guid adminId, DateOnly today)
    {
        var tickets = db.Tickets.AsNoTracking()
            .Where(t => ActiveTicketStatuses.Contains(t.Status) && t.Priority == TicketPriority.Critical)
            .Select(t => new DashboardWorkRow
            {
                Kind = DashboardKinds.Ticket,
                Id = t.Id,
                Title = t.Title,
                Reference = t.Number,
                PriorityRank = t.Priority == TicketPriority.Critical ? 0 : t.Priority == TicketPriority.High ? 1
                    : t.Priority == TicketPriority.Normal ? 2 : 3,
                Status = t.Status == TicketStatus.New ? "New" : t.Status == TicketStatus.InProgress ? "InProgress" : "Waiting",
                DueDate = null,
                CreatedAt = t.CreatedAt
            });
        var tasks = db.WorkTasks.AsNoTracking()
            .Where(t => t.AssignedToId == adminId && ActiveTaskStatuses.Contains(t.Status)
                && (t.Priority == TaskPriority.Critical || t.DueDate < today))
            .Select(t => new DashboardWorkRow
            {
                Kind = DashboardKinds.Task,
                Id = t.Id,
                Title = t.Title,
                Reference = null,
                PriorityRank = t.Priority == TaskPriority.Critical ? 0 : t.Priority == TaskPriority.High ? 1
                    : t.Priority == TaskPriority.Normal ? 2 : 3,
                Status = t.Status == TaskStatus.New ? "New" : t.Status == TaskStatus.InProgress ? "InProgress" : "Blocked",
                DueDate = t.DueDate,
                CreatedAt = t.CreatedAt
            });
        return (tickets, tasks);
    }

    private IQueryable<DashboardWorkRow> ManagerTasks(Guid managerId) => db.WorkTasks.AsNoTracking()
        .Where(t => t.CreatedById == managerId && ActiveTaskStatuses.Contains(t.Status))
        .Select(t => new DashboardWorkRow
        {
            Kind = DashboardKinds.Task,
            Id = t.Id,
            Title = t.Title,
            Reference = null,
            PriorityRank = t.Priority == TaskPriority.Critical ? 0 : t.Priority == TaskPriority.High ? 1
                : t.Priority == TaskPriority.Normal ? 2 : 3,
            Status = t.Status == TaskStatus.New ? "New" : t.Status == TaskStatus.InProgress ? "InProgress" : "Blocked",
            DueDate = t.DueDate,
            CreatedAt = t.CreatedAt
        });

    // Ticket history is visible for every ticket, task history only for assignments addressed to the administrator.
    internal (IQueryable<DashboardAuditRow> Tickets, IQueryable<DashboardAuditRow> Tasks) AuditSides(Guid adminId)
    {
        var ticketEvents = from h in db.TicketHistoryEntries.AsNoTracking()
            join t in db.Tickets.AsNoTracking() on h.TicketId equals t.Id
            join actor in db.Users.AsNoTracking() on h.ActorId equals actor.Id
            select new DashboardAuditRow
            {
                Kind = DashboardKinds.Ticket,
                EventId = h.Id,
                EntityId = h.TicketId,
                Reference = t.Number,
                Title = t.Title,
                EventType = h.EventType.ToString(),
                CreatedAt = h.CreatedAt,
                ActorName = actor.DisplayName,
                OldStatus = h.OldStatus == null ? null : h.OldStatus.ToString(),
                NewStatus = h.NewStatus == null ? null : h.NewStatus.ToString(),
                OldPriority = h.OldPriority == null ? null : h.OldPriority.ToString(),
                NewPriority = h.NewPriority == null ? null : h.NewPriority.ToString(),
                OldDueDate = null,
                NewDueDate = null
            };
        var taskEvents = from h in db.TaskHistoryEntries.AsNoTracking()
            join t in db.WorkTasks.AsNoTracking() on h.TaskId equals t.Id
            join actor in db.Users.AsNoTracking() on h.ActorId equals actor.Id
            where t.AssignedToId == adminId
            select new DashboardAuditRow
            {
                Kind = DashboardKinds.Task,
                EventId = h.Id,
                EntityId = h.TaskId,
                Reference = null,
                Title = t.Title,
                EventType = h.EventType.ToString(),
                CreatedAt = h.CreatedAt,
                ActorName = actor.DisplayName,
                OldStatus = h.OldStatus == null ? null : h.OldStatus.ToString(),
                NewStatus = h.NewStatus == null ? null : h.NewStatus.ToString(),
                OldPriority = h.OldPriority == null ? null : h.OldPriority.ToString(),
                NewPriority = h.NewPriority == null ? null : h.NewPriority.ToString(),
                OldDueDate = h.OldDueDate,
                NewDueDate = h.NewDueDate
            };
        return (ticketEvents, taskEvents);
    }

    // Priority rank, then the earliest deadline (requests without a deadline go last), then the newest items.
    internal static IOrderedQueryable<DashboardWorkRow> Ordered(IQueryable<DashboardWorkRow> rows) => rows
        .OrderBy(r => r.PriorityRank)
        .ThenBy(r => r.DueDate == null ? 1 : 0)
        .ThenBy(r => r.DueDate)
        .ThenByDescending(r => r.CreatedAt)
        .ThenByDescending(r => r.Id)
        .ThenBy(r => r.Kind);

    private static DashboardWorkItem ToItem(DashboardWorkRow row, DateOnly today) => new(
        DashboardKinds.Name(row.Kind), row.Id, row.Title, row.Reference, DashboardKinds.PriorityName(row.PriorityRank),
        row.Status, row.DueDate, row.Kind == DashboardKinds.Task && row.DueDate < today, row.CreatedAt);

    private static int TaskPriorityRank(TaskPriority priority) => priority switch
    {
        TaskPriority.Critical => 0,
        TaskPriority.High => 1,
        TaskPriority.Normal => 2,
        _ => 3
    };
}
