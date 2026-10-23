using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace SchoolCRM.Domain.Equipment;

public sealed class Equipment
{
    public const int NameMaxLength = 200;
    public const int ManufacturerMaxLength = 120;
    public const int ModelMaxLength = 200;
    public const int NumberMaxLength = 100;
    public const int IpMaxLength = 45;
    public const int MacMaxLength = 17;
    public const int LocationMaxLength = 200;
    public const int NotesMaxLength = 2000;

    private Equipment() { }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;
    public string? Manufacturer { get; private set; }
    public string? Model { get; private set; }
    public EquipmentType Type { get; private set; }
    public string? SerialNumber { get; private set; }
    public string? InventoryNumber { get; private set; }
    public string? IpAddress { get; private set; }
    public string? MacAddress { get; private set; }
    public Guid? ClassroomId { get; private set; }
    public string? LocationDescription { get; private set; }
    public EquipmentStatus Status { get; private set; }
    public string? Notes { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    public static Equipment Create(string? name, string? manufacturer, string? model, EquipmentType type,
        string? serialNumber, string? inventoryNumber, string? ipAddress, string? macAddress, Guid? classroomId,
        string? locationDescription, EquipmentStatus status, string? notes)
    {
        var equipment = new Equipment { Id = Guid.NewGuid(), CreatedAt = DateTime.UtcNow };
        equipment.SetFields(name, manufacturer, model, type, serialNumber, inventoryNumber, ipAddress,
            macAddress, classroomId, locationDescription, status, notes);
        return equipment;
    }

    public void Update(string? name, string? manufacturer, string? model, EquipmentType type,
        string? serialNumber, string? inventoryNumber, string? ipAddress, string? macAddress, Guid? classroomId,
        string? locationDescription, EquipmentStatus status, string? notes)
    {
        var before = Fields();
        SetFields(name, manufacturer, model, type, serialNumber, inventoryNumber, ipAddress,
            macAddress, classroomId, locationDescription, status, notes);
        if (before != Fields()) UpdatedAt = DateTime.UtcNow;
    }

    private (string, string?, string?, EquipmentType, string?, string?, string?, string?, Guid?, string?, EquipmentStatus, string?) Fields()
        => (Name, Manufacturer, Model, Type, SerialNumber, InventoryNumber, IpAddress, MacAddress, ClassroomId, LocationDescription, Status, Notes);

    public static Dictionary<string, string[]> Validate(string? name, string? manufacturer, string? model,
        EquipmentType type, string? serialNumber, string? inventoryNumber, string? ipAddress, string? macAddress,
        Guid? classroomId, string? locationDescription, EquipmentStatus status, string? notes)
    {
        var errors = new Dictionary<string, string[]>();
        Check(nameof(Name), name, NameMaxLength, required: true);
        Check(nameof(Manufacturer), manufacturer, ManufacturerMaxLength);
        Check(nameof(Model), model, ModelMaxLength);
        Check(nameof(SerialNumber), serialNumber, NumberMaxLength);
        Check(nameof(InventoryNumber), inventoryNumber, NumberMaxLength);
        Check(nameof(IpAddress), ipAddress, IpMaxLength);
        Check(nameof(MacAddress), macAddress, MacMaxLength);
        Check(nameof(LocationDescription), locationDescription, LocationMaxLength);
        Check(nameof(Notes), notes, NotesMaxLength, multiline: true);
        if (!Enum.IsDefined(type)) errors[nameof(Type)] = ["Выберите допустимый тип оборудования."];
        if (!Enum.IsDefined(status)) errors[nameof(Status)] = ["Выберите допустимый статус оборудования."];
        if (classroomId == Guid.Empty) errors[nameof(ClassroomId)] = ["Укажите непустой идентификатор кабинета UUID."];
        if (Optional(ipAddress) is { } ip && !ValidIp(ip)) errors[nameof(IpAddress)] = ["Укажите корректный IPv4 или IPv6 без порта и зоны."];
        if (Optional(macAddress) is { } mac && !Regex.IsMatch(mac, @"\A[0-9a-fA-F]{2}([:-])(?:[0-9a-fA-F]{2}\1){4}[0-9a-fA-F]{2}\z"))
            errors[nameof(MacAddress)] = ["Укажите MAC из шести пар: 00:11:22:AA:BB:CC или 00-11-22-AA-BB-CC."];
        return errors;

        void Check(string field, string? value, int max, bool required = false, bool multiline = false)
        {
            if ((required && string.IsNullOrWhiteSpace(value)) || value?.Trim().Length > max ||
                value?.Any(c => char.IsControl(c) && !(multiline && c is '\n' or '\r' or '\t')) == true)
                errors[field] = [$"Поле должно содержать {(required ? "от 1 до" : "до")} {max} символов без недопустимых управляющих символов."];
        }
    }

    private static bool ValidIp(string value)
    {
        // TryParse also accepts historical shorthand/hex IPv4; require four decimal octets.
        if (!IPAddress.TryParse(value, out var ip) || value.Contains('%') || value.Contains('[') || value.Contains(']')) return false;
        return ip.AddressFamily == AddressFamily.InterNetworkV6 ||
            (value.Split('.') is { Length: 4 } parts && parts.All(part => part.Length is >= 1 and <= 3 && (part.Length == 1 || part[0] != '0') && part.All(char.IsAsciiDigit)));
    }

    private static string? Optional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private void SetFields(string? name, string? manufacturer, string? model, EquipmentType type,
        string? serialNumber, string? inventoryNumber, string? ipAddress, string? macAddress, Guid? classroomId,
        string? locationDescription, EquipmentStatus status, string? notes)
    {
        if (Validate(name, manufacturer, model, type, serialNumber, inventoryNumber, ipAddress, macAddress,
            classroomId, locationDescription, status, notes).Count != 0) throw new ArgumentException("Некорректные данные оборудования.");
        Name = name!.Trim();
        Manufacturer = Optional(manufacturer);
        Model = Optional(model);
        Type = type;
        SerialNumber = Optional(serialNumber);
        InventoryNumber = Optional(inventoryNumber);
        IpAddress = Optional(ipAddress) is { } ip ? IPAddress.Parse(ip).ToString() : null;
        MacAddress = Optional(macAddress)?.Replace('-', ':').ToUpperInvariant();
        ClassroomId = classroomId;
        LocationDescription = Optional(locationDescription);
        Status = status;
        Notes = Optional(notes);
    }
}
