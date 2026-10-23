using Microsoft.EntityFrameworkCore;
using Npgsql;
using SchoolCRM.Application.Equipment;
using SchoolCRM.Infrastructure.Persistence;
using SchoolCRM.Infrastructure.Persistence.Configurations;
using EquipmentEntity = SchoolCRM.Domain.Equipment.Equipment;

namespace SchoolCRM.Infrastructure.Equipment;

public sealed class EquipmentService(AppDbContext db) : IEquipmentService
{
    private IQueryable<EquipmentResponse> Details(Guid id) =>
        from equipment in db.Equipment.AsNoTracking()
        where equipment.Id == id
        join classroom in db.Classrooms on equipment.ClassroomId equals classroom.Id into classrooms
        from classroom in classrooms.DefaultIfEmpty()
        select new EquipmentResponse(equipment.Id, equipment.Name, equipment.Manufacturer, equipment.Model,
            equipment.Type.ToString(), equipment.SerialNumber, equipment.InventoryNumber, equipment.IpAddress,
            equipment.MacAddress, equipment.ClassroomId, classroom == null ? null : classroom.Number,
            classroom == null ? null : classroom.Name, equipment.LocationDescription, equipment.Status.ToString(),
            equipment.Notes, equipment.CreatedAt, equipment.UpdatedAt);

    public async Task<EquipmentPage> ListAsync(EquipmentListQuery query, CancellationToken token)
    {
        var total = await db.Equipment.CountAsync(token);
        var page = db.Equipment.AsNoTracking().OrderBy(e => e.CreatedAt).ThenBy(e => e.Id)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize);
        var items = await (from equipment in page
            join classroom in db.Classrooms on equipment.ClassroomId equals classroom.Id into classrooms
            from classroom in classrooms.DefaultIfEmpty()
            orderby equipment.CreatedAt, equipment.Id
            select new EquipmentListItemResponse(equipment.Id, equipment.Name, equipment.Manufacturer, equipment.Model,
                equipment.Type.ToString(), equipment.InventoryNumber, equipment.ClassroomId,
                classroom == null ? null : classroom.Number, classroom == null ? null : classroom.Name,
                equipment.Status.ToString())).ToListAsync(token);
        return new(items, query.Page, query.PageSize, total);
    }

    public Task<EquipmentResponse?> GetAsync(Guid id, CancellationToken token) => Details(id).SingleOrDefaultAsync(token);

    public async Task<EquipmentOperationResult> CreateAsync(EquipmentRequest request, CancellationToken token)
    {
        var invalid = await ValidateAsync(request, token);
        if (invalid is not null) return invalid;
        var equipment = EquipmentEntity.Create(request.Name, request.Manufacturer, request.Model, request.GetEquipmentType(),
            request.SerialNumber, request.InventoryNumber, request.IpAddress, request.MacAddress, request.ClassroomId,
            request.LocationDescription, request.GetEquipmentStatus(), request.Notes);
        db.Equipment.Add(equipment);
        return await SaveAsync(equipment, token);
    }

    public async Task<EquipmentOperationResult> UpdateAsync(Guid id, EquipmentRequest request, CancellationToken token)
    {
        var invalid = await ValidateAsync(request, token);
        if (invalid is not null) return invalid;
        var equipment = await db.Equipment.SingleOrDefaultAsync(e => e.Id == id, token);
        if (equipment is null) return new(Error: EquipmentOperationError.NotFound);
        equipment.Update(request.Name, request.Manufacturer, request.Model, request.GetEquipmentType(),
            request.SerialNumber, request.InventoryNumber, request.IpAddress, request.MacAddress, request.ClassroomId,
            request.LocationDescription, request.GetEquipmentStatus(), request.Notes);
        return await SaveAsync(equipment, token);
    }

    private async Task<EquipmentOperationResult?> ValidateAsync(EquipmentRequest request, CancellationToken token)
    {
        var errors = request.Validate();
        if (errors.Count != 0) return new(Error: EquipmentOperationError.Validation, Errors: errors);
        if (request.ClassroomId is { } classroom && !await db.Classrooms.AnyAsync(c => c.Id == classroom, token))
            return MissingClassroom();
        return null;
    }

    private async Task<EquipmentOperationResult> SaveAsync(EquipmentEntity equipment, CancellationToken token)
    {
        try
        {
            await db.SaveChangesAsync(token);
            // Persisted PostgreSQL timestamp precision and current classroom data.
            var value = await GetAsync(equipment.Id, token);
            return value is null ? new(Error: EquipmentOperationError.NotFound) : new(value);
        }
        catch (DbUpdateConcurrencyException) { return new(Error: EquipmentOperationError.Conflict); }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.ForeignKeyViolation, ConstraintName: EquipmentConfiguration.ClassroomForeignKey })
        {
            // A classroom can disappear between validation and SaveChanges; the FK is authoritative.
            return MissingClassroom();
        }
    }

    public async Task<EquipmentOperationResult> DeleteAsync(Guid id, CancellationToken token)
    {
        var equipment = await db.Equipment.SingleOrDefaultAsync(e => e.Id == id, token);
        if (equipment is null) return new(Error: EquipmentOperationError.NotFound);
        db.Equipment.Remove(equipment);
        try
        {
            await db.SaveChangesAsync(token);
            return new();
        }
        catch (DbUpdateConcurrencyException) { return new(Error: EquipmentOperationError.Conflict); }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation })
        {
            // Only deletion of this Equipment is pending; referencing data prevents physical removal.
            return new(Error: EquipmentOperationError.Conflict);
        }
    }

    private static EquipmentOperationResult MissingClassroom() => new(Error: EquipmentOperationError.Validation,
        Errors: new() { ["ClassroomId"] = ["Кабинет не найден. Выберите существующий кабинет или снимите привязку."] });
}
