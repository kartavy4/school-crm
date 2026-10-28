namespace SchoolCRM.Application.Tickets;

public sealed record TicketAttachmentResponse(Guid Id, string OriginalFileName, string ContentType, long SizeBytes,
    TicketPerson UploadedBy, DateTime CreatedAt);
public sealed record TicketAttachmentDownload(string OriginalFileName, byte[] Content);
public enum AttachmentError { Validation, TooLarge, UnsupportedType, NotFound, Limit, Conflict }
public sealed record AttachmentResult(TicketAttachmentResponse? Value = null, AttachmentError? Error = null);

public interface ITicketAttachmentService
{
    Task<bool> CanAccessAsync(Guid ticketId, Guid userId, bool admin, CancellationToken token);
    Task<IReadOnlyList<TicketAttachmentResponse>?> ListAsync(Guid ticketId, Guid userId, bool admin, CancellationToken token);
    Task<AttachmentResult> UploadAsync(Guid ticketId, Guid userId, bool admin, string fileName, string contentType, byte[] bytes, CancellationToken token);
    Task<TicketAttachmentDownload?> DownloadAsync(Guid ticketId, Guid attachmentId, Guid userId, bool admin, CancellationToken token);
}
