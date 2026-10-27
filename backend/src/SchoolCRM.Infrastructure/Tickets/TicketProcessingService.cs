using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SchoolCRM.Application.Authentication;
using SchoolCRM.Application.Tickets;
using SchoolCRM.Domain.Tickets;
using SchoolCRM.Infrastructure.Persistence;

namespace SchoolCRM.Infrastructure.Tickets;

public sealed partial class TicketService
{
    private IQueryable<Ticket> Visible(Guid userId, bool admin)
        => db.Tickets.AsNoTracking().Where(t => admin || t.CreatedById == userId);

    public async Task<TicketPage> ListAsync(Guid currentUserId, bool admin, TicketListQuery query, CancellationToken token)
    {
        var tickets = Visible(currentUserId, admin);
        if (query.Status is not null) { var status = Enum.Parse<TicketStatus>(query.Status); tickets = tickets.Where(t => t.Status == status); }
        if (query.Category is not null) { var category = Enum.Parse<TicketCategory>(query.Category); tickets = tickets.Where(t => t.Category == category); }
        if (query.ClassroomKey is { } classroom) tickets = tickets.Where(t => t.ClassroomId == classroom);
        if (query.SearchText is { } text)
        {
            var pattern = Pattern(text);
            tickets = tickets.Where(t => EF.Functions.ILike(t.Number, pattern, "\\") || EF.Functions.ILike(t.Title, pattern, "\\"));
        }
        var count = await tickets.CountAsync(token);
        var page = tickets.OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.Id)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize);
        var items = await Rows(page).OrderByDescending(r => r.Ticket.CreatedAt).ThenByDescending(r => r.Ticket.Id)
            .Select(r => new TicketListItem(r.Ticket.Id, r.Ticket.Number, r.Ticket.Title, r.Ticket.Category.ToString(),
                r.Ticket.Status.ToString(), r.Ticket.Priority.ToString(), r.Ticket.CreatedAt,
                new TicketPerson(r.Ticket.CreatedById, r.AuthorName),
                r.Ticket.AssignedToId == null ? null : new TicketPerson(r.Ticket.AssignedToId.Value, r.AssigneeName!),
                r.Ticket.ClassroomId, r.ClassroomNumber)).ToListAsync(token);
        return new(items, query.Page, query.PageSize, count);
    }

    public Task<TicketResponse?> GetAsync(Guid id, Guid currentUserId, bool admin, CancellationToken token)
        => Rows(Visible(currentUserId, admin).Where(t => t.Id == id)).Select(Detail).SingleOrDefaultAsync(token);

    public async Task<TicketAssigneePage> AssigneesAsync(TicketAssigneeQuery query, CancellationToken token)
    {
        var users = db.Users.AsNoTracking().Where(u => u.IsActive &&
            (from membership in db.UserRoles join role in db.Roles on membership.RoleId equals role.Id
             where membership.UserId == u.Id && role.Name == AppRoles.Admin select membership).Any());
        if (query.SearchText is { } text)
        {
            var pattern = Pattern(text);
            users = users.Where(u => EF.Functions.ILike(u.DisplayName, pattern, "\\"));
        }
        var count = await users.CountAsync(token);
        var items = await users.OrderBy(u => u.DisplayName).ThenBy(u => u.Id).Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize).Select(u => new TicketPerson(u.Id, u.DisplayName)).ToListAsync(token);
        return new(items, query.Page, query.PageSize, count);
    }

    public Task<TicketUpdateResult> ChangeStatusAsync(Guid id, Guid actorId, ChangeTicketStatusRequest request, CancellationToken token)
        => UpdateAsync(id, actorId, request.Version, request.Validate(), t => t.ChangeStatus(Enum.Parse<TicketStatus>(request.Status!)), null, TicketHistoryEventType.StatusChanged, token);
    public Task<TicketUpdateResult> ChangePriorityAsync(Guid id, Guid actorId, ChangeTicketPriorityRequest request, CancellationToken token)
        => UpdateAsync(id, actorId, request.Version, request.Validate(), t => t.ChangePriority(Enum.Parse<TicketPriority>(request.Priority!)), null, TicketHistoryEventType.PriorityChanged, token);
    public Task<TicketUpdateResult> AssignAsync(Guid id, Guid actorId, AssignTicketRequest request, CancellationToken token)
        => UpdateAsync(id, actorId, request.Version, request.Validate(), t => t.Assign(request.AssignedToId), request.AssignedToId, TicketHistoryEventType.AssigneeChanged, token);

    private async Task<TicketUpdateResult> UpdateAsync(Guid id, Guid actorId, uint version, Dictionary<string, string[]> errors,
        Func<Ticket, bool> change, Guid? candidate, TicketHistoryEventType eventType, CancellationToken token)
    {
        if (errors.Count != 0) return new(Error: TicketOperationError.Validation, Errors: errors);
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        // Lock a candidate before validating activity, and hold the actual Admin membership too.
        // Disable/role deletion either commits before validation or waits until assignment commits.
        if (candidate is { } userId)
        {
            var users = await db.Users.FromSqlInterpolated($"SELECT * FROM \"AspNetUsers\" WHERE \"Id\" = {userId} FOR UPDATE")
                .AsNoTracking().ToListAsync(token);
            if (users.Count != 1 || !users[0].IsActive) return new(Error: TicketOperationError.InvalidAssignee);
            var memberships = await db.Database.SqlQuery<Guid>($"""
                SELECT ur."UserId" AS "Value" FROM "AspNetUserRoles" ur
                JOIN "AspNetRoles" r ON r."Id" = ur."RoleId"
                WHERE ur."UserId" = {userId} AND r."Name" = {AppRoles.Admin} FOR SHARE OF ur, r
                """).ToListAsync(token);
            if (memberships.Count == 0) return new(Error: TicketOperationError.InvalidAssignee);
        }
        var ticket = await db.Tickets.SingleOrDefaultAsync(t => t.Id == id, token);
        if (ticket is null) return new(Error: TicketOperationError.NotFound);
        if (db.Entry(ticket).Property<uint>("Version").CurrentValue != version) return new(Error: TicketOperationError.Conflict);
        var oldStatus = ticket.Status; var oldPriority = ticket.Priority; var oldAssignee = ticket.AssignedToId;
        var changed = change(ticket);
        try
        {
            if (changed)
            {
                var history = eventType switch
                {
                    TicketHistoryEventType.StatusChanged => TicketHistoryEntry.StatusChanged(id, actorId, oldStatus, ticket.Status),
                    TicketHistoryEventType.PriorityChanged => TicketHistoryEntry.PriorityChanged(id, actorId, oldPriority, ticket.Priority),
                    TicketHistoryEventType.AssigneeChanged => TicketHistoryEntry.AssigneeChanged(id, actorId, oldAssignee, ticket.AssignedToId),
                    _ => throw new InvalidOperationException("Unsupported ticket operation.")
                };
                db.TicketHistoryEntries.Add(history!);
                await db.SaveChangesAsync(token); // Ticket xmin predicate + history share this transaction.
            }
            else
            {
                // A no-op must validate its version atomically too, without issuing a false UPDATE.
                var versions = await db.Database.SqlQuery<long>($"SELECT xmin::text::bigint AS \"Value\" FROM \"Tickets\" WHERE \"Id\" = {id} FOR SHARE").ToListAsync(token);
                if (versions.Count != 1 || versions[0] != version) return new(Error: TicketOperationError.Conflict);
            }
            var value = await GetAsync(id, Guid.Empty, true, token);
            await transaction.CommitAsync(token);
            return new(value);
        }
        catch (DbUpdateConcurrencyException) { return new(Error: TicketOperationError.Conflict); }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.ForeignKeyViolation, ConstraintName: "FK_Tickets_AspNetUsers_AssignedToId" })
        { return new(Error: TicketOperationError.InvalidAssignee); }
    }

    private static string Pattern(string text) => "%" + text.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";

    private IQueryable<ReadRow> Rows(IQueryable<Ticket> tickets) =>
        from ticket in tickets
        join author in db.Users.AsNoTracking() on ticket.CreatedById equals author.Id
        join assignee in db.Users.AsNoTracking() on ticket.AssignedToId equals assignee.Id into assignees
        from assignee in assignees.DefaultIfEmpty()
        join room in db.Classrooms.AsNoTracking() on ticket.ClassroomId equals room.Id into rooms
        from room in rooms.DefaultIfEmpty()
        join device in db.Equipment.AsNoTracking() on ticket.EquipmentId equals device.Id into devices
        from device in devices.DefaultIfEmpty()
        select new ReadRow { Ticket = ticket, AuthorName = author.DisplayName,
            AssigneeName = assignee == null ? null : assignee.DisplayName,
            ClassroomNumber = room == null ? null : room.Number, EquipmentName = device == null ? null : device.Name };

    private static readonly Expression<Func<ReadRow, TicketResponse>> Detail = r => new TicketResponse(
        r.Ticket.Id, r.Ticket.Number, r.Ticket.Title, r.Ticket.Description, r.Ticket.Category.ToString(),
        r.Ticket.Status.ToString(), r.Ticket.Priority.ToString(), r.Ticket.CreatedAt, r.Ticket.UpdatedAt,
        r.Ticket.ResolvedAt, r.Ticket.ClosedAt, new TicketPerson(r.Ticket.CreatedById, r.AuthorName),
        r.Ticket.AssignedToId == null ? null : new TicketPerson(r.Ticket.AssignedToId.Value, r.AssigneeName!),
        r.Ticket.ClassroomId, r.ClassroomNumber, r.Ticket.EquipmentId, r.EquipmentName, EF.Property<uint>(r.Ticket, "Version"));
    private sealed class ReadRow
    {
        public Ticket Ticket { get; init; } = null!;
        public string AuthorName { get; init; } = null!;
        public string? AssigneeName { get; init; }
        public string? ClassroomNumber { get; init; }
        public string? EquipmentName { get; init; }
    }
}
