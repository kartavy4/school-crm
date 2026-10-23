using SchoolCRM.Domain.Equipment;

namespace SchoolCRM.Application.Equipment;

public sealed record EquipmentListItemResponse(Guid Id, string Name, string? Manufacturer, string? Model,
    string Type, string? InventoryNumber, Guid? ClassroomId, string? ClassroomNumber, string? ClassroomName, string Status,
    string? IpAddress, string? SerialNumber);

public sealed record EquipmentResponse(Guid Id, string Name, string? Manufacturer, string? Model, string Type,
    string? SerialNumber, string? InventoryNumber, string? IpAddress, string? MacAddress, Guid? ClassroomId,
    string? ClassroomNumber, string? ClassroomName, string? LocationDescription, string Status, string? Notes,
    DateTime CreatedAt, DateTime? UpdatedAt);

public sealed record EquipmentPage(IReadOnlyList<EquipmentListItemResponse> Items, int Page, int PageSize, int TotalCount);

// UUID/boolean query text is validated explicitly so malformed input also returns ValidationProblem.
public sealed record EquipmentListQuery(int Page = 1, int PageSize = 20, string? Search = null,
    string? Type = null, string? Status = null, string? ClassroomId = null, string? WithoutClassroom = null,
    string? SortBy = null, string? SortDirection = null)
{
    public string? SearchText => string.IsNullOrWhiteSpace(Search) ? null : Search.Trim();
    public Guid? ClassroomKey => ClassroomId is null ? null : Guid.Parse(ClassroomId);
    public bool OnlyWithoutClassroom => WithoutClassroom is not null && bool.Parse(WithoutClassroom);

    public Dictionary<string, string[]> Validate()
    {
        var errors = new Dictionary<string, string[]>();
        if (Page is < 1 or > 1_000_000) errors[nameof(Page)] = ["Номер страницы должен быть от 1 до 1000000."];
        if (PageSize is < 1 or > 100) errors[nameof(PageSize)] = ["Размер страницы должен быть от 1 до 100."];
        if (SearchText?.Length > 200 || Search?.Any(char.IsControl) == true)
            errors[nameof(Search)] = ["Поисковая строка должна содержать до 200 символов без управляющих символов."];
        if (Type is not null && !Enum.GetNames<EquipmentType>().Contains(Type))
            errors[nameof(Type)] = ["Выберите допустимый тип оборудования."];
        if (Status is not null && !Enum.GetNames<EquipmentStatus>().Contains(Status))
            errors[nameof(Status)] = ["Выберите допустимый статус оборудования."];
        if (ClassroomId is not null && (!Guid.TryParse(ClassroomId, out var id) || id == Guid.Empty))
            errors[nameof(ClassroomId)] = ["Укажите непустой идентификатор кабинета UUID."];
        if (WithoutClassroom is not null && !bool.TryParse(WithoutClassroom, out _))
            errors[nameof(WithoutClassroom)] = ["Укажите true или false."];
        if (ClassroomId is not null && bool.TryParse(WithoutClassroom, out var without) && without)
            errors[nameof(WithoutClassroom)] = ["Нельзя одновременно выбрать кабинет и оборудование без кабинета."];
        if (SortBy is not null && SortBy is not ("createdAt" or "name" or "manufacturer" or "model" or "type" or "status" or "classroomNumber" or "inventoryNumber"))
            errors[nameof(SortBy)] = ["Выберите допустимое поле сортировки."];
        if (SortDirection is not null && SortDirection is not ("asc" or "desc"))
            errors[nameof(SortDirection)] = ["Направление сортировки должно быть asc или desc."];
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

public enum EquipmentOperationError { Validation, NotFound, Conflict, MaintenanceHistory }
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
