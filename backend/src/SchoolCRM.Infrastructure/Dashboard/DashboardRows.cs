namespace SchoolCRM.Infrastructure.Dashboard;

// Query projections for the merged dashboard lists. They are never persisted and never leave Infrastructure.
internal sealed class DashboardWorkRow
{
    public int Kind { get; init; }
    public Guid Id { get; init; }
    public string Title { get; init; } = null!;
    public string? Reference { get; init; }
    public int PriorityRank { get; init; }
    public string Status { get; init; } = null!;
    public DateOnly? DueDate { get; init; }
    public DateTime CreatedAt { get; init; }
}

internal sealed class DashboardAuditRow
{
    public int Kind { get; init; }
    public Guid EventId { get; init; }
    public Guid EntityId { get; init; }
    public string? Reference { get; init; }
    public string Title { get; init; } = null!;
    public string EventType { get; init; } = null!;
    public DateTime CreatedAt { get; init; }
    public string ActorName { get; init; } = null!;
    public string? OldStatus { get; init; }
    public string? NewStatus { get; init; }
    public string? OldPriority { get; init; }
    public string? NewPriority { get; init; }
    public DateOnly? OldDueDate { get; init; }
    public DateOnly? NewDueDate { get; init; }
}

/// <summary>Kind discriminators of the merged lists. The numeric value is also the stable tie-breaker.</summary>
internal static class DashboardKinds
{
    public const int Ticket = 0;
    public const int Task = 1;

    public static string Name(int kind) => kind == Ticket ? "Ticket" : "WorkTask";

    /// <summary>The priority rank is the only stored order of the shared priority enum: Low, Normal, High, Critical.</summary>
    public static string PriorityName(int rank) => rank switch
    {
        0 => "Critical",
        1 => "High",
        2 => "Normal",
        _ => "Low"
    };
}
