namespace SchoolCRM.Domain.Tickets;

public sealed class TicketAttachment
{
    public const int MaxFileSize = 10 * 1024 * 1024;
    public const int MaxCount = 5;
    public const int FileNameMaxLength = 180;
    private TicketAttachment() { }
    public Guid Id { get; private set; }
    public Guid TicketId { get; private set; }
    public Guid UploadedById { get; private set; }
    public string OriginalFileName { get; private set; } = null!;
    public string ContentType { get; private set; } = null!;
    public long SizeBytes { get; private set; }
    public byte[] Content { get; private set; } = null!;
    public DateTime CreatedAt { get; private set; }

    public static bool ValidFileName(string? name) => !string.IsNullOrWhiteSpace(name) &&
        name.Length <= FileNameMaxLength && name == name.Trim() &&
        !name.Any(c => char.IsControl(c) || char.IsSurrogate(c) || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format ||
            "/\\:<>\"|?*\u2044\u2215\u29f8\uff0f\uff3c".Contains(c)) &&
        name.LastIndexOf('.') > 0 && !name[..name.LastIndexOf('.')].Contains('.');

    public static string? AllowedContentType(string name) => Path.GetExtension(name).ToLowerInvariant() switch
    { ".jpg" or ".jpeg" => "image/jpeg", ".png" => "image/png", _ => null };

    public static TicketAttachment Create(Guid ticketId, Guid uploadedById, string fileName, string contentType, byte[] content)
    {
        if (ticketId == Guid.Empty || uploadedById == Guid.Empty) throw new ArgumentException("Не определена заявка или автор.");
        if (!ValidFileName(fileName) || AllowedContentType(fileName) != contentType) throw new ArgumentException("Некорректное имя или тип файла.");
        if (content.Length is < 1 or > MaxFileSize) throw new ArgumentException("Недопустимый размер файла.");
        return new() { Id = Guid.NewGuid(), TicketId = ticketId, UploadedById = uploadedById,
            OriginalFileName = fileName, ContentType = contentType, SizeBytes = content.LongLength,
            Content = content, CreatedAt = DateTime.UtcNow };
    }
}
