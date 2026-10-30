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
