namespace SchoolCRM.Domain.Tickets;

public enum TicketHistoryEventType { Created, StatusChanged, PriorityChanged, AssigneeChanged, Closed }

// Typed values restrict history to supported ticket operations; there is no arbitrary payload.
public sealed class TicketHistoryEntry
{
    private TicketHistoryEntry() { }
    public Guid Id { get; private set; }
    public Guid TicketId { get; private set; }
    public Guid ActorId { get; private set; }
    public TicketHistoryEventType EventType { get; private set; }
    public TicketStatus? OldStatus { get; private set; }
    public TicketStatus? NewStatus { get; private set; }
    public TicketPriority? OldPriority { get; private set; }
    public TicketPriority? NewPriority { get; private set; }
    public Guid? OldAssigneeId { get; private set; }
    public Guid? NewAssigneeId { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private static TicketHistoryEntry New(Guid ticketId, Guid actorId, TicketHistoryEventType type)
    {
        if (ticketId == Guid.Empty || actorId == Guid.Empty) throw new ArgumentException("Не определена заявка или инициатор.");
        return new() { Id = Guid.NewGuid(), TicketId = ticketId, ActorId = actorId, EventType = type, CreatedAt = DateTime.UtcNow };
    }
    public static TicketHistoryEntry Created(Ticket ticket) => New(ticket.Id, ticket.CreatedById, TicketHistoryEventType.Created);
    public static TicketHistoryEntry? StatusChanged(Guid ticketId, Guid actorId, TicketStatus oldValue, TicketStatus newValue)
    {
        var entry = New(ticketId, actorId, newValue == TicketStatus.Closed ? TicketHistoryEventType.Closed : TicketHistoryEventType.StatusChanged);
        if (!Enum.IsDefined(oldValue) || !Enum.IsDefined(newValue)) throw new ArgumentOutOfRangeException(nameof(newValue));
        if (oldValue == newValue) return null;
        entry.OldStatus = oldValue; entry.NewStatus = newValue; return entry;
    }
    public static TicketHistoryEntry? PriorityChanged(Guid ticketId, Guid actorId, TicketPriority oldValue, TicketPriority newValue)
    {
        var entry = New(ticketId, actorId, TicketHistoryEventType.PriorityChanged);
        if (!Enum.IsDefined(oldValue) || !Enum.IsDefined(newValue)) throw new ArgumentOutOfRangeException(nameof(newValue));
        if (oldValue == newValue) return null;
        entry.OldPriority = oldValue; entry.NewPriority = newValue; return entry;
    }
    public static TicketHistoryEntry? AssigneeChanged(Guid ticketId, Guid actorId, Guid? oldValue, Guid? newValue)
    {
        var entry = New(ticketId, actorId, TicketHistoryEventType.AssigneeChanged);
        if (oldValue == Guid.Empty || newValue == Guid.Empty) throw new ArgumentException("Некорректный исполнитель.");
        if (oldValue == newValue) return null;
        entry.OldAssigneeId = oldValue; entry.NewAssigneeId = newValue; return entry;
    }
}
