namespace SchoolCRM.Domain.Equipment;

public sealed class EquipmentMaintenanceRecord
{
    public const int DescriptionMaxLength = 2000;

    private EquipmentMaintenanceRecord() { }

    public Guid Id { get; private set; }
    public Guid EquipmentId { get; private set; }
    public DateOnly PerformedOn { get; private set; }
    public string Description { get; private set; } = null!;
    public Guid CreatedByUserId { get; private set; }
    public DateTime CreatedAt { get; private set; }

    public static EquipmentMaintenanceRecord Create(Guid equipmentId, DateOnly performedOn, string? description, Guid createdByUserId)
    {
        if (Validate(equipmentId, performedOn, description, createdByUserId).Count != 0)
            throw new ArgumentException("Некорректные данные обслуживания оборудования.");
        return new()
        {
            Id = Guid.NewGuid(), EquipmentId = equipmentId, PerformedOn = performedOn,
            Description = description!.Trim(), CreatedByUserId = createdByUserId, CreatedAt = DateTime.UtcNow
        };
    }

    public static Dictionary<string, string[]> Validate(Guid equipmentId, DateOnly performedOn, string? description, Guid createdByUserId)
    {
        var errors = new Dictionary<string, string[]>();
        if (equipmentId == Guid.Empty) errors[nameof(EquipmentId)] = ["Укажите непустой идентификатор оборудования UUID."];
        if (createdByUserId == Guid.Empty) errors[nameof(CreatedByUserId)] = ["Не определён автор записи."];
        if (performedOn == default) errors[nameof(PerformedOn)] = ["Укажите дату обслуживания."];
        if (string.IsNullOrWhiteSpace(description) || description.Trim().Length > DescriptionMaxLength ||
            description.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t')))
            errors[nameof(Description)] = [$"Опишите выполненные работы: от 1 до {DescriptionMaxLength} символов без недопустимых управляющих символов."];
        return errors;
    }
}
