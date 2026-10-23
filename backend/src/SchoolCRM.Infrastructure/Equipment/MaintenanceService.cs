using Microsoft.EntityFrameworkCore;
using Npgsql;
using SchoolCRM.Application.Equipment;
using SchoolCRM.Domain.Equipment;
using SchoolCRM.Infrastructure.Persistence;
using SchoolCRM.Infrastructure.Persistence.Configurations;

namespace SchoolCRM.Infrastructure.Equipment;

public sealed class MaintenanceService(AppDbContext db) : IMaintenanceService
{
    private IQueryable<MaintenanceRecordResponse> Responses(IQueryable<EquipmentMaintenanceRecord> records) =>
        from record in records
        join author in db.Users.AsNoTracking() on record.CreatedByUserId equals author.Id
        select new MaintenanceRecordResponse(record.Id, record.EquipmentId, record.PerformedOn, record.Description,
            author.DisplayName, record.CreatedAt);

    public async Task<MaintenanceRecordPage?> ListAsync(Guid equipmentId, MaintenanceRecordListQuery query, CancellationToken token)
    {
        if (!await db.Equipment.AsNoTracking().AnyAsync(e => e.Id == equipmentId, token)) return null;
        var source = db.EquipmentMaintenanceRecords.AsNoTracking().Where(r => r.EquipmentId == equipmentId);
        var total = await source.CountAsync(token);
        var page = source.OrderByDescending(r => r.PerformedOn).ThenByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize);
        var items = await Responses(page).ToListAsync(token);
        return new(items, query.Page, query.PageSize, total);
    }

    public async Task<MaintenanceOperationResult> CreateAsync(Guid equipmentId, Guid authorId, CreateMaintenanceRecordRequest request, CancellationToken token)
    {
        var errors = request.Validate(equipmentId, authorId);
        if (errors.Count != 0) return new(Error: MaintenanceOperationError.Validation, Errors: errors);
        if (!await db.Equipment.AsNoTracking().AnyAsync(e => e.Id == equipmentId, token))
            return new(Error: MaintenanceOperationError.NotFound);
        var record = EquipmentMaintenanceRecord.Create(equipmentId, request.PerformedOn!.Value, request.Description, authorId);
        db.EquipmentMaintenanceRecords.Add(record);
        try
        {
            await db.SaveChangesAsync(token);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.ForeignKeyViolation, ConstraintName: EquipmentMaintenanceRecordConfiguration.EquipmentForeignKey
                or EquipmentMaintenanceRecordConfiguration.AuthorForeignKey })
        {
            // Only the expected FK races are conflicts; unrelated database failures remain errors.
            return new(Error: MaintenanceOperationError.Conflict);
        }
        var value = await Responses(db.EquipmentMaintenanceRecords.AsNoTracking().Where(r => r.Id == record.Id)).SingleAsync(token);
        return new(value);
    }
}
