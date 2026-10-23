using SchoolCRM.Domain.Equipment;

namespace SchoolCRM.Application.Equipment;

public sealed record MaintenanceRecordResponse(Guid Id, Guid EquipmentId, DateOnly PerformedOn, string Description,
    string CreatedByDisplayName, DateTime CreatedAt);

public sealed record CreateMaintenanceRecordRequest(DateOnly? PerformedOn, string? Description)
{
    public Dictionary<string, string[]> Validate(Guid equipmentId, Guid authorId)
        => EquipmentMaintenanceRecord.Validate(equipmentId, PerformedOn.GetValueOrDefault(), Description, authorId);
}

public sealed record MaintenanceRecordPage(IReadOnlyList<MaintenanceRecordResponse> Items, int Page, int PageSize, int TotalCount);

public sealed record MaintenanceRecordListQuery(int Page = 1, int PageSize = 20)
{
    public Dictionary<string, string[]> Validate()
    {
        var errors = new Dictionary<string, string[]>();
        if (Page is < 1 or > 1_000_000) errors[nameof(Page)] = ["Номер страницы должен быть от 1 до 1000000."];
        if (PageSize is < 1 or > 100) errors[nameof(PageSize)] = ["Размер страницы должен быть от 1 до 100."];
        return errors;
    }
}

public enum MaintenanceOperationError { Validation, NotFound, Conflict }
public sealed record MaintenanceOperationResult(MaintenanceRecordResponse? Value = null, MaintenanceOperationError? Error = null,
    Dictionary<string, string[]>? Errors = null);

public interface IMaintenanceService
{
    Task<MaintenanceRecordPage?> ListAsync(Guid equipmentId, MaintenanceRecordListQuery query, CancellationToken token);
    Task<MaintenanceOperationResult> CreateAsync(Guid equipmentId, Guid authorId, CreateMaintenanceRecordRequest request, CancellationToken token);
}
