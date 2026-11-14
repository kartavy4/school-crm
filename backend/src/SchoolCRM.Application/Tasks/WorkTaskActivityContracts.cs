using SchoolCRM.Domain.Tasks;
using System.Text.Json.Serialization;

namespace SchoolCRM.Application.Tasks;

public sealed record TaskActivityQuery(int Page = 1, int PageSize = 20)
{
    public Dictionary<string, string[]> Validate() => new WorkTaskLookupQuery(Page, PageSize).Validate();
}

// Only the comment text is accepted; author and time are server controlled.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CreateTaskCommentRequest(string? Text)
{
    public Dictionary<string, string[]> Validate() => TaskComment.Validate(Text);
}

public sealed record TaskCommentResponse(Guid Id, string Text, WorkTaskPerson Author, DateTime CreatedAt);
public sealed record TaskCommentPage(IReadOnlyList<TaskCommentResponse> Items, int Page, int PageSize, int TotalCount);
public sealed record TaskCommentResult(TaskCommentResponse? Value = null, WorkTaskError? Error = null,
    Dictionary<string, string[]>? Errors = null);

public sealed record TaskHistoryResponse(Guid Id, string EventType, WorkTaskPerson Actor, DateTime CreatedAt,
    string? OldStatus, string? NewStatus, string? OldPriority, string? NewPriority,
    DateOnly? OldDueDate, DateOnly? NewDueDate, WorkTaskPerson? OldAssignee, WorkTaskPerson? NewAssignee);
public sealed record TaskHistoryPage(IReadOnlyList<TaskHistoryResponse> Items, int Page, int PageSize, int TotalCount);
