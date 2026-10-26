using System.Globalization;

namespace SchoolCRM.Domain.Tickets;

public sealed class Ticket
{
    public const int TitleMaxLength = 200;
    public const int DescriptionMaxLength = 4000;
    public const int NumberMaxLength = 22; // IT- and at most 19 digits from a positive bigint sequence.

    private Ticket() { }

    public Guid Id { get; private set; }
    public string Number { get; private set; } = null!;
    public string Title { get; private set; } = null!;
    public string Description { get; private set; } = null!;
    public Guid CreatedById { get; private set; }
    public Guid? AssignedToId { get; private set; }
    public Guid? EquipmentId { get; private set; }
    public Guid? ClassroomId { get; private set; }
    public TicketCategory Category { get; private set; }
    public TicketPriority Priority { get; private set; }
    public TicketStatus Status { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }
    public DateTime? ResolvedAt { get; private set; }
    public DateTime? ClosedAt { get; private set; }

    public static Ticket Create(long sequenceNumber, string? title, string? description, TicketCategory category,
        Guid authorId, Guid? classroomId = null, Guid? equipmentId = null)
    {
        if (sequenceNumber <= 0) throw new ArgumentOutOfRangeException(nameof(sequenceNumber));
        if (Validate(title, description, category, authorId, classroomId, equipmentId).Count != 0)
            throw new ArgumentException("Некорректные данные заявки.");
        return new()
        {
            Id = Guid.NewGuid(), Number = "IT-" + sequenceNumber.ToString("D6", CultureInfo.InvariantCulture),
            Title = title!.Trim(), Description = description!.Trim(), Category = category,
            CreatedById = authorId, ClassroomId = classroomId, EquipmentId = equipmentId,
            Priority = TicketPriority.Normal, Status = TicketStatus.New, CreatedAt = DateTime.UtcNow
        };
    }

    public bool ChangeStatus(TicketStatus status)
    {
        if (!Enum.IsDefined(status)) throw new ArgumentOutOfRangeException(nameof(status));
        if (Status == status) return false;
        var now = DateTime.UtcNow;
        if (status == TicketStatus.Resolved)
        {
            ResolvedAt = now;
            ClosedAt = null;
        }
        else if (status == TicketStatus.Closed) ClosedAt = now;
        else { ResolvedAt = null; ClosedAt = null; }
        Status = status;
        UpdatedAt = now;
        return true;
    }

    public bool ChangePriority(TicketPriority priority)
    {
        if (!Enum.IsDefined(priority)) throw new ArgumentOutOfRangeException(nameof(priority));
        if (Priority == priority) return false;
        Priority = priority;
        UpdatedAt = DateTime.UtcNow;
        return true;
    }

    // Eligibility (active Admin) is checked atomically by Infrastructure, outside Domain/Identity.
    public bool Assign(Guid? assigneeId)
    {
        if (assigneeId == Guid.Empty) throw new ArgumentException("Укажите непустой UUID исполнителя.", nameof(assigneeId));
        if (AssignedToId == assigneeId) return false;
        AssignedToId = assigneeId;
        UpdatedAt = DateTime.UtcNow;
        return true;
    }

    public static Dictionary<string, string[]> Validate(string? title, string? description, TicketCategory category,
        Guid authorId, Guid? classroomId, Guid? equipmentId)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > TitleMaxLength || title.Any(char.IsControl))
            errors[nameof(Title)] = [$"Укажите название: от 1 до {TitleMaxLength} символов без управляющих символов."];
        if (string.IsNullOrWhiteSpace(description) || description.Trim().Length > DescriptionMaxLength ||
            description.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t')))
            errors[nameof(Description)] = [$"Опишите проблему: от 1 до {DescriptionMaxLength} символов без недопустимых управляющих символов."];
        if (!Enum.IsDefined(category)) errors[nameof(Category)] = ["Выберите допустимую категорию заявки."];
        if (authorId == Guid.Empty) errors[nameof(CreatedById)] = ["Не определён автор заявки."];
        if (classroomId == Guid.Empty) errors[nameof(ClassroomId)] = ["Укажите непустой идентификатор кабинета UUID."];
        if (equipmentId == Guid.Empty) errors[nameof(EquipmentId)] = ["Укажите непустой идентификатор оборудования UUID."];
        return errors;
    }
}
