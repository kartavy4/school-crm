namespace SchoolCRM.Domain.Tasks;

public sealed class WorkTask
{
    public const int TitleMaxLength = 200;
    public const int DescriptionMaxLength = 4000;
    private WorkTask() { }

    public Guid Id { get; private set; }
    public string Title { get; private set; } = null!;
    public string? Description { get; private set; }
    public Guid CreatedById { get; private set; }
    public Guid AssignedToId { get; private set; }
    public Guid? EquipmentId { get; private set; }
    public TaskPriority Priority { get; private set; }
    public TaskStatus Status { get; private set; }
    public DateOnly DueDate { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }
    public DateTime? CompletedAt { get; private set; }

    public WorkTaskStatusChange ChangeStatus(TaskStatus status, DateTime utcNow)
    {
        if (!Enum.IsDefined(status) || status == TaskStatus.Cancelled)
            return WorkTaskStatusChange.InvalidTransition;
        if (status == Status) return WorkTaskStatusChange.Unchanged;
        var allowed = Status switch
        {
            TaskStatus.New => status is TaskStatus.InProgress or TaskStatus.Blocked or TaskStatus.Completed,
            TaskStatus.InProgress => status is TaskStatus.Blocked or TaskStatus.Completed,
            TaskStatus.Blocked => status is TaskStatus.InProgress or TaskStatus.Completed,
            _ => false
        };
        if (!allowed) return WorkTaskStatusChange.InvalidTransition;
        if (utcNow.Kind != DateTimeKind.Utc) throw new ArgumentException("Требуется серверное время UTC.", nameof(utcNow));
        Status = status;
        UpdatedAt = utcNow;
        CompletedAt = status == TaskStatus.Completed ? utcNow : null;
        return WorkTaskStatusChange.Changed;
    }

    /// <summary>Manager control of priority, deadline and assignee. Only these fields change; the status is never reopened.</summary>
    public WorkTaskManagementChange UpdateManagement(TaskPriority priority, DateOnly dueDate, Guid assignedToId,
        DateTime utcNow)
    {
        if (!Enum.IsDefined(priority)) throw new ArgumentOutOfRangeException(nameof(priority));
        if (assignedToId == Guid.Empty) throw new ArgumentException("Выберите исполнителя.", nameof(assignedToId));
        if (utcNow.Kind != DateTimeKind.Utc) throw new ArgumentException("Требуется серверное время UTC.", nameof(utcNow));
        var change = new WorkTaskManagementChange(priority != Priority, dueDate != DueDate, assignedToId != AssignedToId,
            Priority, DueDate, AssignedToId);
        // A no-op must not touch UpdatedAt, CompletedAt or the stored row.
        if (!change.AnyChanged) return change;
        Priority = priority; DueDate = dueDate; AssignedToId = assignedToId; UpdatedAt = utcNow;
        return change;
    }

    /// <summary>Manager cancellation of an active assignment. A completed assignment cannot be cancelled.</summary>
    public WorkTaskCancelOutcome Cancel(DateTime utcNow)
    {
        if (utcNow.Kind != DateTimeKind.Utc) throw new ArgumentException("Требуется серверное время UTC.", nameof(utcNow));
        if (Status == TaskStatus.Completed) return WorkTaskCancelOutcome.InvalidTransition;
        if (Status == TaskStatus.Cancelled) return WorkTaskCancelOutcome.Unchanged;
        Status = TaskStatus.Cancelled; UpdatedAt = utcNow; return WorkTaskCancelOutcome.Changed;
    }

    public static WorkTask Create(string? title, string? description, Guid createdById, Guid assignedToId,
        TaskPriority priority, DateOnly dueDate, Guid? equipmentId = null)
    {
        if (Validate(title, description, createdById, assignedToId, priority, dueDate, equipmentId).Count != 0)
            throw new ArgumentException("Некорректные данные поручения.");
        return new() { Id = Guid.NewGuid(), Title = title!.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            CreatedById = createdById, AssignedToId = assignedToId, Priority = priority, DueDate = dueDate,
            EquipmentId = equipmentId, Status = TaskStatus.New, CreatedAt = DateTime.UtcNow };
    }

    public static Dictionary<string, string[]> Validate(string? title, string? description, Guid createdById,
        Guid assignedToId, TaskPriority priority, DateOnly? dueDate, Guid? equipmentId)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > TitleMaxLength || title.Any(char.IsControl))
            errors[nameof(Title)] = ["Укажите название от 1 до 200 символов без управляющих символов."];
        if (description?.Trim().Length > DescriptionMaxLength || description?.Any(c => char.IsControl(c) && c is not ('\r' or '\n' or '\t')) == true)
            errors[nameof(Description)] = ["Описание: до 4000 символов; допустимы переносы строк и табуляция."];
        if (createdById == Guid.Empty) errors[nameof(CreatedById)] = ["Не определён автор поручения."];
        if (assignedToId == Guid.Empty) errors[nameof(AssignedToId)] = ["Выберите исполнителя."];
        if (!Enum.IsDefined(priority)) errors[nameof(Priority)] = ["Выберите допустимый приоритет."];
        if (dueDate is null) errors[nameof(DueDate)] = ["Укажите срок выполнения."];
        if (equipmentId == Guid.Empty) errors[nameof(EquipmentId)] = ["Укажите непустой UUID оборудования."];
        return errors;
    }
}

public enum WorkTaskStatusChange { Unchanged, Changed, InvalidTransition }
public enum WorkTaskCancelOutcome { Unchanged, Changed, InvalidTransition }

/// <summary>Describes which manager-controlled fields actually changed, so history stays factual.</summary>
public sealed record WorkTaskManagementChange(bool PriorityChanged, bool DueDateChanged, bool AssigneeChanged,
    TaskPriority OldPriority, DateOnly OldDueDate, Guid OldAssignedToId)
{
    public bool AnyChanged => PriorityChanged || DueDateChanged || AssigneeChanged;
}
