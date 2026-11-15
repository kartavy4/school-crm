namespace SchoolCRM.Application.Dashboard;

// A dashboard is a projection of the existing Tickets and Tasks modules.
// No counters table, no snapshot storage and no separate audit store are introduced.

public sealed record DashboardTicketItem(Guid Id, string Number, string Title, string Status, string Priority,
    DateTime CreatedAt, string AuthorName);

public sealed record DashboardWorkItem(string Kind, Guid Id, string Title, string? Reference, string Priority,
    string Status, DateOnly? DueDate, bool IsOverdue, DateTime CreatedAt);

// The event id is the unique tie-breaker of the history: several events of one record share the same timestamp.
public sealed record DashboardAuditItem(string Kind, Guid EventId, Guid EntityId, string? Reference, string Title,
    string EventType, DateTime CreatedAt, string ActorName, string? OldStatus, string? NewStatus, string? OldPriority,
    string? NewPriority, DateOnly? OldDueDate, DateOnly? NewDueDate);

public sealed record DashboardTicketStatusChange(Guid EventId, Guid TicketId, string TicketNumber, string TicketTitle,
    string EventType, string? OldStatus, string? NewStatus, DateTime CreatedAt, string ActorName);

public sealed record DashboardPriorityCount(string Priority, int Count);

/// <summary>Administrator panel: all tickets and only the assignments of the current administrator.</summary>
public sealed record AdminDashboard(int NewTickets, int InProgressTickets, int ActiveTickets, int ActiveTasks,
    int OverdueTasks, int CriticalTickets, int CriticalTasks, IReadOnlyList<DashboardTicketItem> RecentTickets,
    IReadOnlyList<DashboardWorkItem> UrgentItems);

/// <summary>Manager panel: only the assignments created by the current manager.</summary>
public sealed record ManagerDashboard(int ActiveTasks, int OverdueTasks, int CompletedTasks, int TotalTasks,
    IReadOnlyList<DashboardPriorityCount> PriorityDistribution, IReadOnlyList<DashboardWorkItem> UrgentTasks);

/// <summary>Teacher panel: only the tickets of the current teacher.</summary>
public sealed record TeacherDashboard(int OpenTickets, int TotalTickets,
    IReadOnlyList<DashboardTicketItem> OpenTicketsList,
    IReadOnlyList<DashboardTicketStatusChange> RecentStatusChanges);

public sealed record UnifiedWorkPage(IReadOnlyList<DashboardWorkItem> Items, int Page, int PageSize, int TotalCount);

public sealed record AuditHistoryPage(IReadOnlyList<DashboardAuditItem> Items, int Page, int PageSize, int TotalCount);

public sealed record DashboardWorkQuery(int Page = 1, int PageSize = 20, string? Kind = null)
{
    public string? KindFilter => string.IsNullOrWhiteSpace(Kind) ? null : Kind.Trim();
    public Dictionary<string, string[]> Validate()
    {
        var errors = new Dictionary<string, string[]>();
        if (Page is < 1 or > 1_000_000) errors[nameof(Page)] = ["Номер страницы должен быть от 1 до 1000000."];
        if (PageSize is < 1 or > 100) errors[nameof(PageSize)] = ["Размер страницы должен быть от 1 до 100."];
        if (KindFilter is not null && KindFilter is not ("all" or "ticket" or "task"))
            errors[nameof(Kind)] = ["Выберите all, ticket или task."];
        return errors;
    }
}

public sealed record DashboardHistoryQuery(int Page = 1, int PageSize = 20)
{
    public Dictionary<string, string[]> Validate()
    {
        var errors = new Dictionary<string, string[]>();
        if (Page is < 1 or > 1_000_000) errors[nameof(Page)] = ["Номер страницы должен быть от 1 до 1000000."];
        if (PageSize is < 1 or > 100) errors[nameof(PageSize)] = ["Размер страницы должен быть от 1 до 100."];
        return errors;
    }
}

public interface IDashboardService
{
    Task<AdminDashboard> AdminAsync(Guid adminId, CancellationToken token);
    Task<UnifiedWorkPage> AdminWorkAsync(Guid adminId, DashboardWorkQuery query, CancellationToken token);
    Task<AuditHistoryPage> AdminHistoryAsync(Guid adminId, DashboardHistoryQuery query, CancellationToken token);
    Task<ManagerDashboard> ManagerAsync(Guid managerId, CancellationToken token);
    Task<TeacherDashboard> TeacherAsync(Guid teacherId, CancellationToken token);
}
