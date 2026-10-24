using SchoolCRM.Application.Tickets;
using SchoolCRM.Domain.Tickets;
using Xunit;

namespace SchoolCRM.UnitTests;

public sealed class TicketTests
{
    [Fact]
    public void CreationTrimsTextSetsImmutableNumberIdentityDefaultsAndUtcTime()
    {
        var author = Guid.NewGuid(); var room = Guid.NewGuid(); var device = Guid.NewGuid(); var before = DateTime.UtcNow;
        var ticket = Ticket.Create(1, "  Не работает принтер  ", "  Кириллица / Latin 123\r\nПроверка\tOK <b>text</b>  ", TicketCategory.PrintersScanners, author, room, device);
        Assert.NotEqual(Guid.Empty, ticket.Id); Assert.Equal("IT-000001", ticket.Number);
        Assert.Equal("Не работает принтер", ticket.Title); Assert.Equal("Кириллица / Latin 123\r\nПроверка\tOK <b>text</b>", ticket.Description);
        Assert.Equal(author, ticket.CreatedById); Assert.Equal(room, ticket.ClassroomId); Assert.Equal(device, ticket.EquipmentId);
        Assert.Equal(TicketStatus.New, ticket.Status); Assert.Equal(TicketPriority.Normal, ticket.Priority); Assert.Null(ticket.AssignedToId);
        Assert.Null(ticket.UpdatedAt); Assert.Null(ticket.ResolvedAt); Assert.Null(ticket.ClosedAt);
        Assert.Equal(DateTimeKind.Utc, ticket.CreatedAt.Kind); Assert.InRange(ticket.CreatedAt, before, DateTime.UtcNow);
        Assert.All(typeof(Ticket).GetProperties(), p => Assert.False(p.SetMethod?.IsPublic));
        Assert.NotEqual(ticket.Id, Ticket.Create(2, "a", "b", TicketCategory.Other, author).Id);
    }

    [Theory]
    [InlineData(null)] [InlineData("")] [InlineData(" \t\r\n ")] [InlineData("bad\0")]
    [InlineData("bad\n")] [InlineData("bad\t")] [InlineData("bad\u007f")] [InlineData("bad\u0085")]
    public void RejectsInvalidTitle(string? title)
    {
        Assert.Contains("Title", new CreateTicketRequest(title, "Описание", "Other", null, null).Validate(Guid.NewGuid()));
        Assert.Throws<ArgumentException>(() => Ticket.Create(1, title, "Описание", TicketCategory.Other, Guid.NewGuid()));
    }

    [Theory]
    [InlineData(null)] [InlineData("")] [InlineData(" \t\r\n ")] [InlineData("bad\0")]
    [InlineData("bad\u0001")] [InlineData("bad\u007f")] [InlineData("bad\u0085")]
    public void RejectsInvalidDescription(string? description)
        => Assert.Contains("Description", new CreateTicketRequest("Title", description, "Other", null, null).Validate(Guid.NewGuid()));

    [Fact]
    public void EnforcesTrimmedLimitsAndOptionalNonemptyIdentifiers()
    {
        var author = Guid.NewGuid();
        var ticket = Ticket.Create(1, " " + new string('я', 200) + " ", " " + new string('я', 4000) + " ", TicketCategory.Other, author);
        Assert.Equal(200, ticket.Title.Length); Assert.Equal(4000, ticket.Description.Length);
        Assert.Null(ticket.ClassroomId); Assert.Null(ticket.EquipmentId);
        var errors = Ticket.Validate(new string('x', 201), new string('x', 4001), (TicketCategory)999, Guid.Empty, Guid.Empty, Guid.Empty);
        Assert.Equal(6, errors.Count);
        foreach (var field in new[] { "Title", "Description", "Category", "CreatedById", "ClassroomId", "EquipmentId" }) Assert.Contains(field, errors);
    }

    [Theory]
    [InlineData(null)] [InlineData("")] [InlineData("unknown")] [InlineData("other")] [InlineData("Other ")]
    [InlineData("0")] [InlineData("-1")] [InlineData("Other, Accounts")]
    public void RequestRejectsNoncanonicalCategories(string? category)
        => Assert.Contains("Category", new CreateTicketRequest("a", "b", category, null, null).Validate(Guid.NewGuid()));

    [Fact]
    public void AllApprovedCategoriesAndOnlyAllowedRequestFieldsAreSupported()
    {
        Assert.Equal(7, Enum.GetValues<TicketCategory>().Length);
        foreach (var category in Enum.GetNames<TicketCategory>())
            Assert.Empty(new CreateTicketRequest("a", "b", category, null, null).Validate(Guid.NewGuid()));
        Assert.Equal(new[] { "Category", "ClassroomId", "Description", "EquipmentId", "Title" },
            typeof(CreateTicketRequest).GetProperties().Select(p => p.Name).Order().ToArray());
        Assert.Equal(new[] { "New", "InProgress", "Waiting", "Resolved", "Closed" }, Enum.GetNames<TicketStatus>());
        Assert.Equal(new[] { "Low", "Normal", "High", "Critical" }, Enum.GetNames<TicketPriority>());
    }

    [Theory]
    [InlineData(999999L, "IT-999999")] [InlineData(1000000L, "IT-1000000")] [InlineData(long.MaxValue, "IT-9223372036854775807")]
    public void NumberGrowsWithoutTruncation(long number, string expected)
        => Assert.Equal(expected, Ticket.Create(number, "a", "b", TicketCategory.Other, Guid.NewGuid()).Number);

    [Theory]
    [InlineData(0)] [InlineData(-1)]
    public void RejectsInvalidSequenceNumber(long number)
        => Assert.Throws<ArgumentOutOfRangeException>(() => Ticket.Create(number, "a", "b", TicketCategory.Other, Guid.NewGuid()));
}
