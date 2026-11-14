using SchoolCRM.Domain.Tasks;
using System.Globalization;
using System.Text.Json.Serialization;
using WorkTaskStatus = SchoolCRM.Domain.Tasks.TaskStatus;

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
    DateTime CreatedAt, WorkTaskPerson CreatedBy, WorkTaskPerson AssignedTo, WorkTaskEquipment? Equipment,
    bool IsOverdue, uint Version);
public sealed record WorkTaskDetail(Guid Id, string Title, string? Description, string Priority, string Status,
    DateOnly DueDate, DateTime CreatedAt, DateTime? UpdatedAt, DateTime? CompletedAt,
    WorkTaskPerson CreatedBy, WorkTaskPerson AssignedTo, WorkTaskEquipment? Equipment, bool IsOverdue, uint Version);
public sealed record WorkTaskPage(IReadOnlyList<WorkTaskListItem> Items, int Page, int PageSize, int TotalCount);
public sealed record WorkTaskAssigneePage(IReadOnlyList<WorkTaskPerson> Items, int Page, int PageSize, int TotalCount);
public sealed record WorkTaskEquipmentPage(IReadOnlyList<WorkTaskEquipment> Items, int Page, int PageSize, int TotalCount);
public enum WorkTaskError { Validation, InvalidAssignee, Conflict, NotFound, StaleVersion, InvalidTransition }
public sealed record WorkTaskResult(WorkTaskDetail? Value = null, WorkTaskError? Error = null, Dictionary<string, string[]>? Errors = null);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ChangeWorkTaskStatusRequest(string? Status, [property: JsonNumberHandling(JsonNumberHandling.Strict)] uint Version)
{
    public Dictionary<string, string[]> Validate()
    {
        var errors = new Dictionary<string, string[]>();
        if (!Enum.TryParse<WorkTaskStatus>(Status, out var value) || Enum.GetName(value) != Status || value == WorkTaskStatus.Cancelled)
            errors[nameof(Status)] = ["Укажите канонический рабочий статус поручения; отмена исполнителем недоступна."];
        if (Version == 0) errors[nameof(Version)] = ["Укажите версию поручения."];
        return errors;
    }
}

// The manager controls exactly three fields plus the expected version. Everything else is server controlled.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ManageWorkTaskRequest(string? Priority, DateOnly? DueDate, Guid? AssignedToId,
    [property: JsonNumberHandling(JsonNumberHandling.Strict)] uint Version)
{
    public TaskPriority GetPriority() => Enum.TryParse<TaskPriority>(Priority, out var value) && Enum.GetName(value) == Priority
        ? value : (TaskPriority)(-1);
    public Dictionary<string, string[]> Validate()
    {
        var errors = new Dictionary<string, string[]>();
        if (!Enum.IsDefined(GetPriority())) errors[nameof(Priority)] = ["Выберите допустимый приоритет."];
        if (DueDate is null) errors[nameof(DueDate)] = ["Укажите календарный срок выполнения."];
        if (AssignedToId is null || AssignedToId == Guid.Empty) errors[nameof(AssignedToId)] = ["Выберите активного IT-администратора."];
        if (Version == 0) errors[nameof(Version)] = ["Укажите версию поручения."];
        return errors;
    }
}

// The cancellation request carries only the expected version.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CancelWorkTaskRequest([property: JsonNumberHandling(JsonNumberHandling.Strict)] uint Version)
{
    public Dictionary<string, string[]> Validate()
    {
        var errors = new Dictionary<string, string[]>();
        if (Version == 0) errors[nameof(Version)] = ["Укажите версию поручения."];
        return errors;
    }
}

public sealed record WorkTaskListQuery(int Page = 1, int PageSize = 20, string? Scope = null,
    string? Priority = null, string? DueFrom = null, string? DueTo = null, bool? OverdueOnly = null, string? Sort = null)
{
    public DateOnly? FromDate => ParseDate(DueFrom);
    public DateOnly? ToDate => ParseDate(DueTo);
    private static DateOnly? ParseDate(string? text) => DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture,
        DateTimeStyles.None, out var date) ? date : null;
    public Dictionary<string, string[]> Validate()
    {
        var errors = new WorkTaskLookupQuery(Page, PageSize).Validate();
        if (Scope is not null && Scope is not ("created" or "assigned")) errors[nameof(Scope)] = ["Выберите created или assigned."];
        if (Priority is not null && (!Enum.TryParse<TaskPriority>(Priority, out var priority) || Enum.GetName(priority) != Priority))
            errors[nameof(Priority)] = ["Выберите допустимый приоритет."];
        if (DueFrom is not null && FromDate is null) errors[nameof(DueFrom)] = ["Укажите дату YYYY-MM-DD."];
        if (DueTo is not null && ToDate is null) errors[nameof(DueTo)] = ["Укажите дату YYYY-MM-DD."];
        if (FromDate > ToDate) errors[nameof(DueTo)] = ["Конец диапазона должен быть не раньше начала."];
        if (Sort is not null && Sort is not ("createdDesc" or "urgency")) errors[nameof(Sort)] = ["Выберите createdDesc или urgency."];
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
    Task<WorkTaskResult> ChangeStatusAsync(Guid id, Guid actorId, ChangeWorkTaskStatusRequest request, CancellationToken token);
    Task<WorkTaskResult> UpdateManagementAsync(Guid id, Guid managerId, ManageWorkTaskRequest request, CancellationToken token);
    Task<WorkTaskResult> CancelAsync(Guid id, Guid managerId, CancelWorkTaskRequest request, CancellationToken token);
    Task<TaskCommentPage?> CommentsAsync(Guid id, Guid userId, bool manager, bool admin, TaskActivityQuery query, CancellationToken token);
    Task<TaskCommentResult> AddCommentAsync(Guid id, Guid userId, bool manager, bool admin, CreateTaskCommentRequest request, CancellationToken token);
    Task<TaskHistoryPage?> HistoryAsync(Guid id, Guid userId, bool manager, bool admin, TaskActivityQuery query, CancellationToken token);
    Task<WorkTaskAssigneePage> AssigneesAsync(WorkTaskLookupQuery query, CancellationToken token);
    Task<WorkTaskEquipmentPage> EquipmentAsync(WorkTaskLookupQuery query, CancellationToken token);
}
