using SchoolCRM.Domain.Tickets;

namespace SchoolCRM.Application.Tickets;

// Explicit allowlist: identity, number, timestamps and workflow fields are always server controlled.
public sealed record CreateTicketRequest(string? Title, string? Description, string? Category, Guid? ClassroomId, Guid? EquipmentId)
{
    public TicketCategory GetCategory() => Enum.TryParse<TicketCategory>(Category, out var parsed) && Enum.GetName(parsed) == Category
        ? parsed : (TicketCategory)(-1);
    public Dictionary<string, string[]> Validate(Guid authorId)
        => Ticket.Validate(Title, Description, GetCategory(), authorId, ClassroomId, EquipmentId);
}

public sealed record TicketCreatedResponse(Guid Id, string Number, string Title, string Description, string Category,
    Guid? ClassroomId, string? ClassroomNumber, Guid? EquipmentId, string? EquipmentName,
    string Status, string Priority, DateTime CreatedAt);

public enum TicketOperationError { Validation, Conflict }
public sealed record TicketOperationResult(TicketCreatedResponse? Value = null, TicketOperationError? Error = null,
    Dictionary<string, string[]>? Errors = null);

public interface ITicketService
{
    Task<TicketOperationResult> CreateAsync(Guid authorId, CreateTicketRequest request, CancellationToken token);
}
