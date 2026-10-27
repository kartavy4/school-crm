using Microsoft.EntityFrameworkCore;
using Npgsql;
using SchoolCRM.Application.Tickets;
using SchoolCRM.Domain.Tickets;

namespace SchoolCRM.Infrastructure.Tickets;

public sealed partial class TicketService
{
    public async Task<TicketCommentPage?> CommentsAsync(Guid id, Guid userId, bool admin, TicketActivityQuery query, CancellationToken token)
    {
        if (!await Visible(userId, admin).AnyAsync(t => t.Id == id, token)) return null;
        var comments = db.TicketComments.AsNoTracking().Where(c => c.TicketId == id);
        var count = await comments.CountAsync(token);
        var items = await CommentRows(comments.OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize))
            .ToListAsync(token);
        return new(items, query.Page, query.PageSize, count);
    }

    public async Task<TicketCommentResult> AddCommentAsync(Guid id, Guid userId, bool admin, CreateTicketCommentRequest request, CancellationToken token)
    {
        // Ownership before validation or data projection: an inaccessible ticket always looks absent.
        if (!await Visible(userId, admin).AnyAsync(t => t.Id == id, token)) return new(Error: TicketOperationError.NotFound);
        var errors = request.Validate();
        if (errors.Count != 0) return new(Error: TicketOperationError.Validation, Errors: errors);
        var comment = TicketComment.Create(id, userId, request.Text);
        db.TicketComments.Add(comment);
        try { await db.SaveChangesAsync(token); }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.ForeignKeyViolation, ConstraintName: "FK_TicketComments_Tickets_TicketId" or "FK_TicketComments_AspNetUsers_AuthorId" })
        { return new(Error: TicketOperationError.Conflict); }
        return new(await CommentRows(db.TicketComments.AsNoTracking().Where(c => c.Id == comment.Id)).SingleAsync(token));
    }

    private IQueryable<TicketCommentResponse> CommentRows(IQueryable<TicketComment> comments) =>
        from c in comments
        join author in db.Users.AsNoTracking() on c.AuthorId equals author.Id
        orderby c.CreatedAt descending, c.Id descending
        select new TicketCommentResponse(c.Id, c.Text, new TicketPerson(author.Id, author.DisplayName), c.CreatedAt);

    public async Task<TicketHistoryPage?> HistoryAsync(Guid id, Guid userId, bool admin, TicketActivityQuery query, CancellationToken token)
    {
        if (!await Visible(userId, admin).AnyAsync(t => t.Id == id, token)) return null;
        var history = db.TicketHistoryEntries.AsNoTracking().Where(h => h.TicketId == id);
        var count = await history.CountAsync(token);
        var page = history.OrderByDescending(h => h.CreatedAt).ThenByDescending(h => h.Id)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize);
        var items = await (from h in page
            join actor in db.Users.AsNoTracking() on h.ActorId equals actor.Id
            join oldUser in db.Users.AsNoTracking() on h.OldAssigneeId equals oldUser.Id into oldUsers
            from oldUser in oldUsers.DefaultIfEmpty()
            join newUser in db.Users.AsNoTracking() on h.NewAssigneeId equals newUser.Id into newUsers
            from newUser in newUsers.DefaultIfEmpty()
            orderby h.CreatedAt descending, h.Id descending
            select new TicketHistoryResponse(h.Id, h.EventType.ToString(), new TicketPerson(actor.Id, actor.DisplayName), h.CreatedAt,
                h.OldStatus == null ? null : h.OldStatus.ToString(), h.NewStatus == null ? null : h.NewStatus.ToString(),
                h.OldPriority == null ? null : h.OldPriority.ToString(), h.NewPriority == null ? null : h.NewPriority.ToString(),
                oldUser == null ? null : new TicketPerson(oldUser.Id, oldUser.DisplayName),
                newUser == null ? null : new TicketPerson(newUser.Id, newUser.DisplayName))).ToListAsync(token);
        return new(items, query.Page, query.PageSize, count);
    }
}
