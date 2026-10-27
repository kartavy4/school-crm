namespace SchoolCRM.Domain.Tickets;

public sealed class TicketComment
{
    public const int TextMaxLength = 4000;
    private TicketComment() { }
    public Guid Id { get; private set; }
    public Guid TicketId { get; private set; }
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

    public static TicketComment Create(Guid ticketId, Guid authorId, string? text)
    {
        if (ticketId == Guid.Empty || authorId == Guid.Empty) throw new ArgumentException("Не определена заявка или автор.");
        if (Validate(text).Count != 0) throw new ArgumentException("Некорректный комментарий.", nameof(text));
        return new() { Id = Guid.NewGuid(), TicketId = ticketId, AuthorId = authorId, Text = text!.Trim(), CreatedAt = DateTime.UtcNow };
    }
}
