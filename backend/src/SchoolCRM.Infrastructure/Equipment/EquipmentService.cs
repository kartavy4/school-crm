using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using SchoolCRM.Domain.Equipment;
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
        var source = db.Equipment.AsNoTracking();
        if (query.SearchText is { } search)
        {
            var pattern = "%" + search.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
            source = source.Where(e => EF.Functions.ILike(e.Name, pattern, "\\") ||
                (e.Manufacturer != null && EF.Functions.ILike(e.Manufacturer, pattern, "\\")) ||
                (e.Model != null && EF.Functions.ILike(e.Model, pattern, "\\")) ||
                (e.IpAddress != null && EF.Functions.ILike(e.IpAddress, pattern, "\\")) ||
                (e.SerialNumber != null && EF.Functions.ILike(e.SerialNumber, pattern, "\\")) ||
                (e.InventoryNumber != null && EF.Functions.ILike(e.InventoryNumber, pattern, "\\")));
        }
        if (query.Type is { } type)
        {
            var value = Enum.Parse<EquipmentType>(type);
            source = source.Where(e => e.Type == value);
        }
        if (query.Status is { } status)
        {
            var value = Enum.Parse<EquipmentStatus>(status);
            source = source.Where(e => e.Status == value);
        }
        if (query.ClassroomKey is { } classroomId) source = source.Where(e => e.ClassroomId == classroomId);
        if (query.OnlyWithoutClassroom) source = source.Where(e => e.ClassroomId == null);
        var total = await source.CountAsync(token);
        var rows = from equipment in source
            join classroom in db.Classrooms on equipment.ClassroomId equals classroom.Id into classrooms
            from classroom in classrooms.DefaultIfEmpty()
            select new ListRow { Equipment = equipment, ClassroomNumber = classroom == null ? null : classroom.Number,
                ClassroomName = classroom == null ? null : classroom.Name };
        var descending = query.SortDirection == "desc";
        var ordered = query.SortBy switch
        {
            "name" => Order(rows, r => r.Equipment.Name, descending),
            "manufacturer" => OrderNullable(rows, r => r.Equipment.Manufacturer, r => r.Equipment.Manufacturer == null, descending),
            "model" => OrderNullable(rows, r => r.Equipment.Model, r => r.Equipment.Model == null, descending),
            "inventoryNumber" => OrderNullable(rows, r => r.Equipment.InventoryNumber, r => r.Equipment.InventoryNumber == null, descending),
            "classroomNumber" => OrderNullable(rows, r => r.ClassroomNumber, r => r.ClassroomNumber == null, descending),
            // EF converts enums to their stored canonical strings: order is lexical, not the enum ordinal or UI label.
            "type" => Order(rows, r => r.Equipment.Type, descending),
            "status" => Order(rows, r => r.Equipment.Status, descending),
            _ => Order(rows, r => r.Equipment.CreatedAt, descending)
        };
        var items = await ordered.ThenBy(r => r.Equipment.Id)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .Select(r => new EquipmentListItemResponse(r.Equipment.Id, r.Equipment.Name, r.Equipment.Manufacturer,
                r.Equipment.Model, r.Equipment.Type.ToString(), r.Equipment.InventoryNumber, r.Equipment.ClassroomId,
                r.ClassroomNumber, r.ClassroomName, r.Equipment.Status.ToString(), r.Equipment.IpAddress,
                r.Equipment.SerialNumber)).ToListAsync(token);
        return new(items, query.Page, query.PageSize, total);
    }

    private sealed class ListRow
    {
        public required EquipmentEntity Equipment { get; init; }
        public string? ClassroomNumber { get; init; }
        public string? ClassroomName { get; init; }
    }

    private static IOrderedQueryable<ListRow> Order<T>(IQueryable<ListRow> source,
        Expression<Func<ListRow, T>> key, bool descending)
        => descending ? source.OrderByDescending(key) : source.OrderBy(key);

    private static IOrderedQueryable<ListRow> OrderNullable(IQueryable<ListRow> source,
        Expression<Func<ListRow, string?>> key, Expression<Func<ListRow, bool>> isNull, bool descending)
    {
        var ordered = source.OrderBy(isNull);
        return descending ? ordered.ThenByDescending(key) : ordered.ThenBy(key);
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
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.ForeignKeyViolation, ConstraintName: EquipmentMaintenanceRecordConfiguration.EquipmentForeignKey })
        {
            return new(Error: EquipmentOperationError.MaintenanceHistory);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation })
        {
            // Only deletion of this Equipment is pending; referencing data prevents physical removal.
            return new(Error: EquipmentOperationError.Conflict);
        }
    }

    private static EquipmentOperationResult MissingClassroom() => new(Error: EquipmentOperationError.Validation,
        Errors: new() { ["ClassroomId"] = ["Кабинет не найден. Выберите существующий кабинет или снимите привязку."] });
}
