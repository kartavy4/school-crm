using Microsoft.EntityFrameworkCore;
using Npgsql;
using SchoolCRM.Application.Tickets;
using SchoolCRM.Domain.Tickets;
using SchoolCRM.Infrastructure.Persistence;

namespace SchoolCRM.Infrastructure.Tickets;

public sealed class TicketAttachmentService(AppDbContext db) : ITicketAttachmentService
{
    public Task<bool> CanAccessAsync(Guid ticketId, Guid userId, bool admin, CancellationToken token) =>
        db.Tickets.AsNoTracking().AnyAsync(t => t.Id == ticketId && (admin || t.CreatedById == userId), token);

    public async Task<IReadOnlyList<TicketAttachmentResponse>?> ListAsync(Guid ticketId, Guid userId, bool admin, CancellationToken token)
    {
        if (!await CanAccessAsync(ticketId, userId, admin, token)) return null;
        return await Rows(db.TicketAttachments.AsNoTracking().Where(a => a.TicketId == ticketId)).ToListAsync(token);
    }
    private IQueryable<TicketAttachmentResponse> Rows(IQueryable<TicketAttachment> attachments) =>
        from a in attachments
        join u in db.Users.AsNoTracking() on a.UploadedById equals u.Id
        orderby a.CreatedAt descending, a.Id descending
        select new TicketAttachmentResponse(a.Id, a.OriginalFileName, a.ContentType, a.SizeBytes, new TicketPerson(u.Id, u.DisplayName), a.CreatedAt);

    public async Task<AttachmentResult> UploadAsync(Guid ticketId, Guid userId, bool admin, string fileName, string contentType, byte[] bytes, CancellationToken token)
    {
        if (!await CanAccessAsync(ticketId, userId, admin, token)) return new(Error: AttachmentError.NotFound);
        if (!TicketAttachment.ValidFileName(fileName)) return new(Error: AttachmentError.Validation);
        var expectedType = TicketAttachment.AllowedContentType(fileName);
        if (expectedType is null || expectedType != contentType) return new(Error: AttachmentError.UnsupportedType);
        if (bytes.Length > TicketAttachment.MaxFileSize) return new(Error: AttachmentError.TooLarge);
        if (bytes.Length == 0) return new(Error: AttachmentError.Validation);
        if (!TicketImageValidation.IsValid(bytes, expectedType)) return new(Error: AttachmentError.UnsupportedType);

        // Serialize count + insert for this parent without UPDATE (xmin and business timestamps stay unchanged).
        // Do not hold a row lock while reading an untrusted, potentially slow request body.
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(token);
            var locked = await db.Database.SqlQuery<Guid>($"SELECT \"Id\" AS \"Value\" FROM \"Tickets\" WHERE \"Id\" = {ticketId} AND ({admin} OR \"CreatedById\" = {userId}) FOR NO KEY UPDATE").ToListAsync(token);
            if (locked.Count == 0) return new(Error: AttachmentError.NotFound);
            if (await db.TicketAttachments.CountAsync(a => a.TicketId == ticketId, token) >= TicketAttachment.MaxCount) return new(Error: AttachmentError.Limit);
            var attachment = TicketAttachment.Create(ticketId, userId, fileName, expectedType, bytes);
            db.TicketAttachments.Add(attachment);
            await db.SaveChangesAsync(token);
            var response = await Rows(db.TicketAttachments.AsNoTracking().Where(a => a.Id == attachment.Id)).SingleAsync(token);
            await transaction.CommitAsync(token);
            return new(response);
        }
        catch (PostgresException exception) when (exception.SqlState is PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.SerializationFailure)
        { return new(Error: AttachmentError.Conflict); }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException pg &&
            (pg.SqlState is PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.SerializationFailure ||
             pg.SqlState == PostgresErrorCodes.ForeignKeyViolation && pg.ConstraintName is "FK_TicketAttachments_AspNetUsers_UploadedById" or "FK_TicketAttachments_Tickets_TicketId"))
        { return new(Error: AttachmentError.Conflict); }

    }

    public async Task<TicketAttachmentDownload?> DownloadAsync(Guid ticketId, Guid attachmentId, Guid userId, bool admin, CancellationToken token)
    {
        if (!await CanAccessAsync(ticketId, userId, admin, token)) return null;
        return await db.TicketAttachments.AsNoTracking().Where(a => a.TicketId == ticketId && a.Id == attachmentId)
            .Select(a => new TicketAttachmentDownload(a.OriginalFileName, a.Content)).SingleOrDefaultAsync(token);
    }

}
