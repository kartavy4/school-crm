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

public enum TicketOperationError { Validation, Conflict, NotFound, InvalidAssignee }
public sealed record TicketOperationResult(TicketCreatedResponse? Value = null, TicketOperationError? Error = null,
    Dictionary<string, string[]>? Errors = null);

public interface ITicketService
{
    Task<TicketCommentPage?> CommentsAsync(Guid id, Guid userId, bool admin, TicketActivityQuery query, CancellationToken token);
    Task<TicketCommentResult> AddCommentAsync(Guid id, Guid userId, bool admin, CreateTicketCommentRequest request, CancellationToken token);
    Task<TicketHistoryPage?> HistoryAsync(Guid id, Guid userId, bool admin, TicketActivityQuery query, CancellationToken token);
    Task<TicketPage> ListAsync(Guid currentUserId, bool admin, TicketListQuery query, CancellationToken token);
    Task<TicketResponse?> GetAsync(Guid id, Guid currentUserId, bool admin, CancellationToken token);
    Task<TicketAssigneePage> AssigneesAsync(TicketAssigneeQuery query, CancellationToken token);
    Task<TicketUpdateResult> ChangeStatusAsync(Guid id, Guid actorId, ChangeTicketStatusRequest request, CancellationToken token);
    Task<TicketUpdateResult> ChangePriorityAsync(Guid id, Guid actorId, ChangeTicketPriorityRequest request, CancellationToken token);
    Task<TicketUpdateResult> AssignAsync(Guid id, Guid actorId, AssignTicketRequest request, CancellationToken token);
    Task<TicketOperationResult> CreateAsync(Guid authorId, CreateTicketRequest request, CancellationToken token);
}


public sealed record TicketPerson(Guid Id, string DisplayName);
public sealed record TicketListItem(Guid Id, string Number, string Title, string Category, string Status, string Priority,
    DateTime CreatedAt, TicketPerson Author, TicketPerson? Assignee, Guid? ClassroomId, string? ClassroomNumber);
public sealed record TicketResponse(Guid Id, string Number, string Title, string Description, string Category,
    string Status, string Priority, DateTime CreatedAt, DateTime? UpdatedAt, DateTime? ResolvedAt, DateTime? ClosedAt,
    TicketPerson Author, TicketPerson? Assignee, Guid? ClassroomId, string? ClassroomNumber,
    Guid? EquipmentId, string? EquipmentName, uint Version);
public sealed record TicketPage(IReadOnlyList<TicketListItem> Items, int Page, int PageSize, int TotalCount);
public sealed record TicketAssigneePage(IReadOnlyList<TicketPerson> Items, int Page, int PageSize, int TotalCount);
public sealed record TicketUpdateResult(TicketResponse? Value = null, TicketOperationError? Error = null,
    Dictionary<string, string[]>? Errors = null);

public sealed record TicketListQuery(int Page = 1, int PageSize = 20, string? Search = null,
    string? Status = null, string? Category = null, string? ClassroomId = null)
{
    public string? SearchText => string.IsNullOrWhiteSpace(Search) ? null : Search.Trim();
    public Guid? ClassroomKey => ClassroomId is null ? null : Guid.Parse(ClassroomId);
    public Dictionary<string, string[]> Validate()
    {
        var errors = new TicketAssigneeQuery(Page, PageSize, Search).Validate();
        if (Status is not null && !Enum.GetNames<TicketStatus>().Contains(Status))
            errors[nameof(Status)] = ["Выберите допустимый статус."];
        if (Category is not null && !Enum.GetNames<TicketCategory>().Contains(Category))
            errors[nameof(Category)] = ["Выберите допустимую категорию."];
        if (ClassroomId is not null && (!Guid.TryParse(ClassroomId, out var id) || id == Guid.Empty))
            errors[nameof(ClassroomId)] = ["Укажите непустой UUID кабинета."];
        return errors;
    }
}

public sealed record TicketAssigneeQuery(int Page = 1, int PageSize = 20, string? Search = null)
{
    public string? SearchText => string.IsNullOrWhiteSpace(Search) ? null : Search.Trim();
    public Dictionary<string, string[]> Validate()
    {
        var errors = new Dictionary<string, string[]>();
        if (Page is < 1 or > 1_000_000) errors[nameof(Page)] = ["Номер страницы должен быть от 1 до 1000000."];
        if (PageSize is < 1 or > 100) errors[nameof(PageSize)] = ["Размер страницы должен быть от 1 до 100."];
        if (SearchText?.Length > 200 || Search?.Any(char.IsControl) == true)
            errors[nameof(Search)] = ["Поиск: до 200 символов без управляющих символов."];
        return errors;
    }
}

public sealed record ChangeTicketStatusRequest(string? Status, uint Version)
{
    public Dictionary<string, string[]> Validate() => TicketUpdateValidation.Validate<TicketStatus>(Status, nameof(Status), Version);
}
public sealed record ChangeTicketPriorityRequest(string? Priority, uint Version)
{
    public Dictionary<string, string[]> Validate() => TicketUpdateValidation.Validate<TicketPriority>(Priority, nameof(Priority), Version);
}
public sealed record AssignTicketRequest(Guid? AssignedToId, uint Version)
{
    public Dictionary<string, string[]> Validate()
    {
        var errors = TicketUpdateValidation.VersionErrors(Version);
        if (AssignedToId == Guid.Empty) errors[nameof(AssignedToId)] = ["Укажите непустой UUID исполнителя."];
        return errors;
    }
}
internal static class TicketUpdateValidation
{
    internal static Dictionary<string, string[]> VersionErrors(uint version) => version == 0
        ? new() { ["Version"] = ["Укажите версию заявки из актуальной карточки."] } : new();
    internal static Dictionary<string, string[]> Validate<T>(string? value, string field, uint version) where T : struct, Enum
    {
        var errors = VersionErrors(version);
        if (value is null || !Enum.GetNames<T>().Contains(value)) errors[field] = ["Выберите допустимое значение."];
        return errors;
    }
}
