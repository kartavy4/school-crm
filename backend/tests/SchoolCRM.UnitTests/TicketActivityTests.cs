using SchoolCRM.Application.Tickets;
using SchoolCRM.Domain.Tickets;
using Xunit;

namespace SchoolCRM.UnitTests;

public sealed class TicketActivityTests
{
    [Fact]
    public void CommentTrimsTextPreservesUnicodeHtmlAndMultilineAndUsesServerIdentityTime()
    {
        var ticket = Guid.NewGuid(); var author = Guid.NewGuid(); var before = DateTime.UtcNow;
        var comment = TicketComment.Create(ticket, author, "  Кириллица Latin 123 <script>alert(1)</script>\r\n\tТекст  ");
        Assert.Equal(ticket, comment.TicketId); Assert.Equal(author, comment.AuthorId); Assert.NotEqual(Guid.Empty, comment.Id);
        Assert.Equal("Кириллица Latin 123 <script>alert(1)</script>\r\n\tТекст", comment.Text);
        Assert.Equal(DateTimeKind.Utc, comment.CreatedAt.Kind); Assert.InRange(comment.CreatedAt, before, DateTime.UtcNow);
        Assert.Equal(4000, TicketComment.Create(ticket, author, " " + new string('я',4000) + " ").Text.Length);
        Assert.All(typeof(TicketComment).GetProperties().Where(p => p.SetMethod is not null), p => Assert.True(p.SetMethod!.IsPrivate));
    }
    [Theory]
    [InlineData(null)] [InlineData("")] [InlineData(" \r\n\t ")] [InlineData("a\0b")] [InlineData("a\u0001b")] [InlineData("a\u007fb")] [InlineData("a\u0085b")]
    public void CommentRejectsInvalidText(string? value)
    {
        Assert.NotEmpty(new CreateTicketCommentRequest(value).Validate());
        Assert.Throws<ArgumentException>(() => TicketComment.Create(Guid.NewGuid(), Guid.NewGuid(), value));
    }
    [Fact]
    public void CommentRejectsTooLongTextOrEmptyIdentifiers()
    {
        Assert.NotEmpty(TicketComment.Validate(new string('x',4001)));
        Assert.Throws<ArgumentException>(() => TicketComment.Create(Guid.Empty, Guid.NewGuid(), "text"));
        Assert.Throws<ArgumentException>(() => TicketComment.Create(Guid.NewGuid(), Guid.Empty, "text"));
        Assert.Empty(new TicketActivityQuery().Validate());
        foreach (var query in new[] { new TicketActivityQuery(0), new TicketActivityQuery(1_000_001), new TicketActivityQuery(PageSize:101), new TicketActivityQuery(PageSize:0) }) Assert.NotEmpty(query.Validate());
    }
    [Fact]
    public void CreatedHistoryContainsOnlyStableIdsTypeAndUtcTime()
    {
        var ticket = Ticket.Create(1,"Title","Description",TicketCategory.Other,Guid.NewGuid());
        var history = TicketHistoryEntry.Created(ticket);
        Assert.Equal(ticket.Id, history.TicketId); Assert.Equal(ticket.CreatedById, history.ActorId); Assert.Equal(TicketHistoryEventType.Created, history.EventType);
        Assert.Equal(DateTimeKind.Utc, history.CreatedAt.Kind); Assert.Null(history.OldStatus); Assert.Null(history.NewStatus); Assert.Null(history.NewPriority); Assert.Null(history.NewAssigneeId);
        Assert.All(typeof(TicketHistoryEntry).GetProperties().Where(p => p.SetMethod is not null), p => Assert.True(p.SetMethod!.IsPrivate));
    }
    [Theory]
    [InlineData(TicketStatus.New,TicketStatus.InProgress,TicketHistoryEventType.StatusChanged)]
    [InlineData(TicketStatus.Resolved,TicketStatus.Closed,TicketHistoryEventType.Closed)]
    [InlineData(TicketStatus.Closed,TicketStatus.New,TicketHistoryEventType.StatusChanged)]
    public void StatusHistoryUsesOneCorrectEvent(TicketStatus oldValue, TicketStatus newValue, TicketHistoryEventType type)
    {
        var history = TicketHistoryEntry.StatusChanged(Guid.NewGuid(),Guid.NewGuid(),oldValue,newValue)!;
        Assert.Equal(type, history.EventType); Assert.Equal(oldValue,history.OldStatus); Assert.Equal(newValue,history.NewStatus); Assert.Null(history.NewPriority);
    }
    [Fact]
    public void TypedHistoryRejectsInvalidValuesAndActorAndOmitsNoops()
    {
        var id = Guid.NewGuid(); var actor = Guid.NewGuid();
        var priority = TicketHistoryEntry.PriorityChanged(id, actor, TicketPriority.Normal, TicketPriority.High)!;
        Assert.Equal(TicketHistoryEventType.PriorityChanged,priority.EventType); Assert.Equal(TicketPriority.Normal,priority.OldPriority); Assert.Equal(TicketPriority.High,priority.NewPriority);
        var assigned = TicketHistoryEntry.AssigneeChanged(id, actor, null, actor)!;
        Assert.Null(assigned.OldAssigneeId); Assert.Equal(actor,assigned.NewAssigneeId);
        var removed = TicketHistoryEntry.AssigneeChanged(id,actor,actor,null)!; Assert.Equal(actor,removed.OldAssigneeId); Assert.Null(removed.NewAssigneeId);
        Assert.Null(TicketHistoryEntry.StatusChanged(id,actor,TicketStatus.New,TicketStatus.New));
        Assert.Null(TicketHistoryEntry.PriorityChanged(id,actor,TicketPriority.Normal,TicketPriority.Normal));
        Assert.Null(TicketHistoryEntry.AssigneeChanged(id,actor,null,null));
        Assert.Throws<ArgumentException>(() => TicketHistoryEntry.StatusChanged(id,Guid.Empty,TicketStatus.New,TicketStatus.Closed));
        Assert.Throws<ArgumentException>(() => TicketHistoryEntry.PriorityChanged(Guid.Empty,actor,TicketPriority.Low,TicketPriority.High));
        Assert.Throws<ArgumentOutOfRangeException>(() => TicketHistoryEntry.StatusChanged(id,actor,(TicketStatus)999,TicketStatus.New));
        Assert.Throws<ArgumentOutOfRangeException>(() => TicketHistoryEntry.PriorityChanged(id,actor,TicketPriority.Normal,(TicketPriority)999));
        Assert.Throws<ArgumentException>(() => TicketHistoryEntry.AssigneeChanged(id,actor,null,Guid.Empty));
        Assert.Equal(5,Enum.GetValues<TicketHistoryEventType>().Length);
    }
}
