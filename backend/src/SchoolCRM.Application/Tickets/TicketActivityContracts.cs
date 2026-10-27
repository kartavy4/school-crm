using SchoolCRM.Domain.Tickets;

namespace SchoolCRM.Application.Tickets;

public sealed record TicketActivityQuery(int Page = 1, int PageSize = 20)
{
    public Dictionary<string, string[]> Validate() => new TicketAssigneeQuery(Page, PageSize).Validate();
}
public sealed record CreateTicketCommentRequest(string? Text)
{
    public Dictionary<string, string[]> Validate() => TicketComment.Validate(Text);
}
public sealed record TicketCommentResponse(Guid Id, string Text, TicketPerson Author, DateTime CreatedAt);
public sealed record TicketCommentPage(IReadOnlyList<TicketCommentResponse> Items, int Page, int PageSize, int TotalCount);
public sealed record TicketCommentResult(TicketCommentResponse? Value = null, TicketOperationError? Error = null,
    Dictionary<string, string[]>? Errors = null);
public sealed record TicketHistoryResponse(Guid Id, string EventType, TicketPerson Actor, DateTime CreatedAt,
    string? OldStatus, string? NewStatus, string? OldPriority, string? NewPriority,
    TicketPerson? OldAssignee, TicketPerson? NewAssignee);
public sealed record TicketHistoryPage(IReadOnlyList<TicketHistoryResponse> Items, int Page, int PageSize, int TotalCount);
