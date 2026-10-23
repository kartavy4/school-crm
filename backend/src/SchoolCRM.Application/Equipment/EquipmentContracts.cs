using SchoolCRM.Domain.Equipment;

namespace SchoolCRM.Application.Equipment;

public sealed record EquipmentListItemResponse(Guid Id, string Name, string? Manufacturer, string? Model,
    string Type, string? InventoryNumber, Guid? ClassroomId, string? ClassroomNumber, string? ClassroomName, string Status);

public sealed record EquipmentResponse(Guid Id, string Name, string? Manufacturer, string? Model, string Type,
    string? SerialNumber, string? InventoryNumber, string? IpAddress, string? MacAddress, Guid? ClassroomId,
    string? ClassroomNumber, string? ClassroomName, string? LocationDescription, string Status, string? Notes,
    DateTime CreatedAt, DateTime? UpdatedAt);

public sealed record EquipmentPage(IReadOnlyList<EquipmentListItemResponse> Items, int Page, int PageSize, int TotalCount);

public sealed record EquipmentListQuery(int Page = 1, int PageSize = 20)
{
    public Dictionary<string, string[]> Validate()
    {
        var errors = new Dictionary<string, string[]>();
        if (Page is < 1 or > 1_000_000) errors[nameof(Page)] = ["Номер страницы должен быть от 1 до 1000000."];
        if (PageSize is < 1 or > 100) errors[nameof(PageSize)] = ["Размер страницы должен быть от 1 до 100."];
        return errors;
    }
}

// Explicit allowlist shared by POST/PUT. API enum values are case-sensitive names, never numbers.
public sealed record EquipmentRequest(string? Name, string? Manufacturer, string? Model, string? Type,
    string? SerialNumber, string? InventoryNumber, string? IpAddress, string? MacAddress, Guid? ClassroomId,
    string? LocationDescription, string? Status, string? Notes)
{
    public EquipmentType GetEquipmentType() => Parse<EquipmentType>(Type);
    public EquipmentStatus GetEquipmentStatus() => Parse<EquipmentStatus>(Status);
    public Dictionary<string, string[]> Validate() => Domain.Equipment.Equipment.Validate(Name, Manufacturer, Model,
        GetEquipmentType(), SerialNumber, InventoryNumber, IpAddress, MacAddress, ClassroomId, LocationDescription, GetEquipmentStatus(), Notes);

    private static T Parse<T>(string? value) where T : struct, Enum
        => Enum.TryParse<T>(value, out var parsed) && Enum.GetName(parsed) == value ? parsed : (T)Enum.ToObject(typeof(T), -1);
}

public enum EquipmentOperationError { Validation, NotFound, Conflict }
public sealed record EquipmentOperationResult(EquipmentResponse? Value = null, EquipmentOperationError? Error = null,
    Dictionary<string, string[]>? Errors = null);

public interface IEquipmentService
{
    Task<EquipmentPage> ListAsync(EquipmentListQuery query, CancellationToken token);
    Task<EquipmentResponse?> GetAsync(Guid id, CancellationToken token);
    Task<EquipmentOperationResult> CreateAsync(EquipmentRequest request, CancellationToken token);
    Task<EquipmentOperationResult> UpdateAsync(Guid id, EquipmentRequest request, CancellationToken token);
    Task<EquipmentOperationResult> DeleteAsync(Guid id, CancellationToken token);
}
