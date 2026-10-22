namespace SchoolCRM.Domain.Classrooms;

public sealed class Classroom
{
    public const int NumberMaxLength = 32;
    public const int NameMaxLength = 200;
    public const int DescriptionMaxLength = 2000;

    private Classroom() { }

    public Guid Id { get; private set; }
    public string Number { get; private set; } = null!;
    public string? Name { get; private set; }
    public int? Floor { get; private set; }
    public string? Description { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    public static Classroom Create(string? number, string? name, int? floor, string? description)
    {
        var classroom = new Classroom { Id = Guid.NewGuid(), CreatedAt = DateTime.UtcNow };
        classroom.SetFields(number, name, floor, description);
        return classroom;
    }

    public void Update(string? number, string? name, int? floor, string? description)
    {
        var before = (Number, Name, Floor, Description);
        SetFields(number, name, floor, description);
        if (before != (Number, Name, Floor, Description)) UpdatedAt = DateTime.UtcNow;
    }

    public static Dictionary<string, string[]> Validate(string? number, string? name, string? description)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(number) || number.Trim().Length > NumberMaxLength || number.Any(char.IsControl))
            errors[nameof(Number)] = ["Укажите номер длиной до 32 символов без управляющих символов."];
        if (name?.Trim().Length > NameMaxLength || name?.Any(char.IsControl) == true)
            errors[nameof(Name)] = ["Название должно содержать до 200 символов без управляющих символов."];
        // Multiline plain text is allowed; PostgreSQL text cannot contain NUL.
        if (description?.Trim().Length > DescriptionMaxLength || description?.Contains('\0') == true)
            errors[nameof(Description)] = ["Описание должно содержать до 2000 символов без нулевого символа."];
        return errors;
    }

    private void SetFields(string? number, string? name, int? floor, string? description)
    {
        if (Validate(number, name, description).Count != 0) throw new ArgumentException("Некорректные данные кабинета.");
        Number = number!.Trim();
        Name = string.IsNullOrWhiteSpace(name) ? null : name.Trim();
        Floor = floor;
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
    }
}
