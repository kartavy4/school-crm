namespace SchoolCRM.Domain.Tasks;

// Append-only comment of an assignment. Comments are never edited or deleted through the API.
public sealed class TaskComment
{
    public const int TextMaxLength = 4000;
    private TaskComment() { }

    public Guid Id { get; private set; }
    public Guid TaskId { get; private set; }
    public Guid AuthorId { get; private set; }
    public string Text { get; private set; } = null!;
    public DateTime CreatedAt { get; private set; }

    public static Dictionary<string, string[]> Validate(string? text)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(text) || text.Trim().Length > TextMaxLength ||
            text.Any(c => char.IsControl(c) && c is not ('\r' or '\n' or '\t')))
            errors[nameof(Text)] = [$"Введите комментарий: от 1 до {TextMaxLength} символов без недопустимых управляющих символов."];
        return errors;
    }

    public static TaskComment Create(Guid taskId, Guid authorId, string? text, DateTime utcNow)
    {
        if (taskId == Guid.Empty || authorId == Guid.Empty) throw new ArgumentException("Не определено поручение или автор.");
        if (utcNow.Kind != DateTimeKind.Utc) throw new ArgumentException("Требуется серверное время UTC.", nameof(utcNow));
        if (Validate(text).Count != 0) throw new ArgumentException("Некорректный комментарий.", nameof(text));
        return new() { Id = Guid.NewGuid(), TaskId = taskId, AuthorId = authorId, Text = text!.Trim(), CreatedAt = utcNow };
    }
}
