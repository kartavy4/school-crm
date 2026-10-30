using SchoolCRM.Domain.Tasks;

namespace SchoolCRM.Application.Tasks;

// The six editable fields are an allowlist. Identity, status and timestamps are server controlled.
public sealed record CreateWorkTaskRequest(string? Title, string? Description, Guid AssignedToId,
    string? Priority, DateOnly? DueDate, Guid? EquipmentId)
{
    public TaskPriority GetPriority() => Enum.TryParse<TaskPriority>(Priority, out var value) && Enum.GetName(value) == Priority
        ? value : (TaskPriority)(-1);
    public Dictionary<string, string[]> Validate(Guid authorId)
        => WorkTask.Validate(Title, Description, authorId, AssignedToId, GetPriority(), DueDate, EquipmentId);
}
public sealed record WorkTaskPerson(Guid Id, string DisplayName);
public sealed record WorkTaskEquipment(Guid Id, string Name, string? ClassroomNumber);
public sealed record WorkTaskListItem(Guid Id, string Title, string Priority, string Status, DateOnly DueDate,
    DateTime CreatedAt, WorkTaskPerson CreatedBy, WorkTaskPerson AssignedTo, WorkTaskEquipment? Equipment);
public sealed record WorkTaskDetail(Guid Id, string Title, string? Description, string Priority, string Status,
    DateOnly DueDate, DateTime CreatedAt, DateTime? UpdatedAt, DateTime? CompletedAt,
    WorkTaskPerson CreatedBy, WorkTaskPerson AssignedTo, WorkTaskEquipment? Equipment);
public sealed record WorkTaskPage(IReadOnlyList<WorkTaskListItem> Items, int Page, int PageSize, int TotalCount);
public sealed record WorkTaskAssigneePage(IReadOnlyList<WorkTaskPerson> Items, int Page, int PageSize, int TotalCount);
public sealed record WorkTaskEquipmentPage(IReadOnlyList<WorkTaskEquipment> Items, int Page, int PageSize, int TotalCount);
public enum WorkTaskError { Validation, InvalidAssignee, Conflict }
public sealed record WorkTaskResult(WorkTaskDetail? Value = null, WorkTaskError? Error = null, Dictionary<string, string[]>? Errors = null);

public sealed record WorkTaskListQuery(int Page = 1, int PageSize = 20, string? Scope = null)
{
    public Dictionary<string, string[]> Validate()
    {
        var errors = new WorkTaskLookupQuery(Page, PageSize).Validate();
        if (Scope is not null && Scope is not ("created" or "assigned")) errors[nameof(Scope)] = ["Выберите created или assigned."];
        return errors;
    }
}
public sealed record WorkTaskLookupQuery(int Page = 1, int PageSize = 20, string? Search = null)
{
    public string? SearchText => string.IsNullOrWhiteSpace(Search) ? null : Search.Trim();
    public Dictionary<string, string[]> Validate()
    {
        var errors = new Dictionary<string, string[]>();
        if (Page is < 1 or > 1_000_000) errors[nameof(Page)] = ["Номер страницы должен быть от 1 до 1000000."];
        if (PageSize is < 1 or > 100) errors[nameof(PageSize)] = ["Размер страницы должен быть от 1 до 100."];
        if (SearchText?.Length > 200 || Search?.Any(char.IsControl) == true) errors[nameof(Search)] = ["Поиск: до 200 символов без управляющих символов."];
        return errors;
    }
}
public interface IWorkTaskService
{
    Task<WorkTaskResult> CreateAsync(Guid authorId, CreateWorkTaskRequest request, CancellationToken token);
    Task<WorkTaskPage> ListAsync(Guid userId, WorkTaskListQuery query, CancellationToken token);
    Task<WorkTaskDetail?> GetAsync(Guid id, Guid userId, bool manager, bool admin, CancellationToken token);
    Task<WorkTaskAssigneePage> AssigneesAsync(WorkTaskLookupQuery query, CancellationToken token);
    Task<WorkTaskEquipmentPage> EquipmentAsync(WorkTaskLookupQuery query, CancellationToken token);
}
