using Microsoft.EntityFrameworkCore;
using Npgsql;
using SchoolCRM.Application.Tickets;
using SchoolCRM.Domain.Tickets;
using SchoolCRM.Infrastructure.Persistence;
using SchoolCRM.Infrastructure.Persistence.Configurations;

namespace SchoolCRM.Infrastructure.Tickets;

public sealed partial class TicketService(AppDbContext db) : ITicketService
{
    public async Task<TicketOperationResult> CreateAsync(Guid authorId, CreateTicketRequest request, CancellationToken token)
    {
        var errors = request.Validate(authorId);
        if (errors.Count != 0) return new(Error: TicketOperationError.Validation, Errors: errors);
        if (request.ClassroomId is { } classroomId && !await db.Classrooms.AsNoTracking().AnyAsync(c => c.Id == classroomId, token))
            errors[nameof(request.ClassroomId)] = ["Выбранный кабинет не существует."];
        if (request.EquipmentId is { } equipmentId && !await db.Equipment.AsNoTracking().AnyAsync(e => e.Id == equipmentId, token))
            errors[nameof(request.EquipmentId)] = ["Выбранное оборудование не существует."];
        if (errors.Count != 0) return new(Error: TicketOperationError.Validation, Errors: errors);

        // PostgreSQL nextval is atomic across processes. Rollbacks may leave gaps; never reuse numbers.
        var number = await db.Database.SqlQueryRaw<long>("SELECT nextval('\"TicketNumbers\"') AS \"Value\"").SingleAsync(token);
        var ticket = Ticket.Create(number, request.Title, request.Description, request.GetCategory(), authorId, request.ClassroomId, request.EquipmentId);
        db.Tickets.Add(ticket);
        db.TicketHistoryEntries.Add(TicketHistoryEntry.Created(ticket));
        try
        {
            await db.SaveChangesAsync(token);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.ForeignKeyViolation, ConstraintName: TicketConfiguration.EquipmentForeignKey
                or TicketConfiguration.ClassroomForeignKey or TicketConfiguration.AuthorForeignKey })
        {
            return new(Error: TicketOperationError.Conflict);
        }
        var value = await (from saved in db.Tickets.AsNoTracking().Where(t => t.Id == ticket.Id)
            join room in db.Classrooms.AsNoTracking() on saved.ClassroomId equals room.Id into rooms
            from room in rooms.DefaultIfEmpty()
            join device in db.Equipment.AsNoTracking() on saved.EquipmentId equals device.Id into devices
            from device in devices.DefaultIfEmpty()
            select new TicketCreatedResponse(saved.Id, saved.Number, saved.Title, saved.Description, saved.Category.ToString(),
                saved.ClassroomId, room == null ? null : room.Number, saved.EquipmentId, device == null ? null : device.Name,
                saved.Status.ToString(), saved.Priority.ToString(), saved.CreatedAt)).SingleAsync(token);
        return new(value);
    }
}
