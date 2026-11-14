namespace SchoolCRM.Domain.Tasks;

public enum TaskHistoryEventType { Created, PriorityChanged, DueDateChanged, AssigneeChanged, StatusChanged, Completed, Cancelled }

// Typed values restrict the history to supported assignment operations; there is no arbitrary payload.
public sealed class TaskHistoryEntry
{
    private TaskHistoryEntry() { }

    public Guid Id { get; private set; }
    public Guid TaskId { get; private set; }
    public Guid ActorId { get; private set; }
    public TaskHistoryEventType EventType { get; private set; }
    public TaskStatus? OldStatus { get; private set; }
    public TaskStatus? NewStatus { get; private set; }
    public TaskPriority? OldPriority { get; private set; }
    public TaskPriority? NewPriority { get; private set; }
    public DateOnly? OldDueDate { get; private set; }
    public DateOnly? NewDueDate { get; private set; }
    public Guid? OldAssigneeId { get; private set; }
    public Guid? NewAssigneeId { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private static TaskHistoryEntry New(Guid taskId, Guid actorId, TaskHistoryEventType type, DateTime utcNow)
    {
        if (taskId == Guid.Empty || actorId == Guid.Empty) throw new ArgumentException("Не определено поручение или инициатор.");
        if (utcNow.Kind != DateTimeKind.Utc) throw new ArgumentException("Требуется серверное время UTC.", nameof(utcNow));
        return new() { Id = Guid.NewGuid(), TaskId = taskId, ActorId = actorId, EventType = type, CreatedAt = utcNow };
    }

    public static TaskHistoryEntry Created(Guid taskId, Guid actorId, DateTime createdAt)
        => New(taskId, actorId, TaskHistoryEventType.Created, createdAt);

    public static TaskHistoryEntry? PriorityChanged(Guid taskId, Guid actorId, TaskPriority oldValue, TaskPriority newValue, DateTime utcNow)
    {
        if (!Enum.IsDefined(oldValue) || !Enum.IsDefined(newValue)) throw new ArgumentOutOfRangeException(nameof(newValue));
        if (oldValue == newValue) return null;
        var entry = New(taskId, actorId, TaskHistoryEventType.PriorityChanged, utcNow);
        entry.OldPriority = oldValue; entry.NewPriority = newValue; return entry;
    }

    public static TaskHistoryEntry? DueDateChanged(Guid taskId, Guid actorId, DateOnly oldValue, DateOnly newValue, DateTime utcNow)
    {
        if (oldValue == newValue) return null;
        var entry = New(taskId, actorId, TaskHistoryEventType.DueDateChanged, utcNow);
        entry.OldDueDate = oldValue; entry.NewDueDate = newValue; return entry;
    }

    public static TaskHistoryEntry? AssigneeChanged(Guid taskId, Guid actorId, Guid oldValue, Guid newValue, DateTime utcNow)
    {
        if (oldValue == Guid.Empty || newValue == Guid.Empty) throw new ArgumentException("Некорректный исполнитель.");
        if (oldValue == newValue) return null;
        var entry = New(taskId, actorId, TaskHistoryEventType.AssigneeChanged, utcNow);
        entry.OldAssigneeId = oldValue; entry.NewAssigneeId = newValue; return entry;
    }

    /// <summary>Completion and cancellation are recorded once, not as a status change plus a second event.</summary>
    public static TaskHistoryEntry? StatusChanged(Guid taskId, Guid actorId, TaskStatus oldValue, TaskStatus newValue, DateTime utcNow)
    {
        if (!Enum.IsDefined(oldValue) || !Enum.IsDefined(newValue)) throw new ArgumentOutOfRangeException(nameof(newValue));
        if (oldValue == newValue) return null;
        var type = newValue switch
        {
            TaskStatus.Completed => TaskHistoryEventType.Completed,
            TaskStatus.Cancelled => TaskHistoryEventType.Cancelled,
            _ => TaskHistoryEventType.StatusChanged
        };
        var entry = New(taskId, actorId, type, utcNow);
        entry.OldStatus = oldValue; entry.NewStatus = newValue; return entry;
    }
}
