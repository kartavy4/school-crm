using SchoolCRM.Application.Tickets;
using SchoolCRM.Domain.Tickets;
using Xunit;

namespace SchoolCRM.UnitTests;

public sealed class TicketProcessingTests
{
    private static Ticket Create() => Ticket.Create(1, "Title", "Description", TicketCategory.Other, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
    [Fact]
    public void StatusTimestampsAreUtcAndReopeningClearsCompletionWithoutChangingCreation()
    {
        var ticket = Create(); var id = ticket.Id; var created = ticket.CreatedAt; var author = ticket.CreatedById;
        Assert.False(ticket.ChangeStatus(TicketStatus.New)); Assert.Null(ticket.UpdatedAt);
        Assert.True(ticket.ChangeStatus(TicketStatus.Resolved)); var resolved = ticket.ResolvedAt; var updated = ticket.UpdatedAt;
        Assert.NotNull(resolved); Assert.Equal(DateTimeKind.Utc, resolved.Value.Kind); Assert.Null(ticket.ClosedAt);
        Assert.False(ticket.ChangeStatus(TicketStatus.Resolved)); Assert.Equal(updated, ticket.UpdatedAt); Assert.Equal(resolved, ticket.ResolvedAt);
        Assert.True(ticket.ChangeStatus(TicketStatus.Closed)); Assert.Equal(resolved, ticket.ResolvedAt); Assert.NotNull(ticket.ClosedAt);
        var closed = ticket.ClosedAt; updated = ticket.UpdatedAt;
        Assert.False(ticket.ChangeStatus(TicketStatus.Closed)); Assert.Equal(closed, ticket.ClosedAt); Assert.Equal(updated, ticket.UpdatedAt);
        ticket.ChangeStatus(TicketStatus.Resolved); Assert.Null(ticket.ClosedAt); Assert.True(ticket.ResolvedAt >= resolved);
        ticket.ChangeStatus(TicketStatus.InProgress); Assert.Null(ticket.ResolvedAt); Assert.Null(ticket.ClosedAt);
        ticket.ChangeStatus(TicketStatus.Closed); Assert.Null(ticket.ResolvedAt); Assert.NotNull(ticket.ClosedAt);
        ticket.ChangeStatus(TicketStatus.Waiting); Assert.Null(ticket.ResolvedAt); Assert.Null(ticket.ClosedAt);
        Assert.Equal(id, ticket.Id); Assert.Equal(created, ticket.CreatedAt); Assert.Equal(author, ticket.CreatedById); Assert.Equal("IT-000001", ticket.Number);
        Assert.Equal("Title", ticket.Title); Assert.Equal("Description", ticket.Description);
    }
    [Theory]
    [InlineData(TicketStatus.New)] [InlineData(TicketStatus.InProgress)] [InlineData(TicketStatus.Waiting)]
    public void ActiveStatusesClearBothDatesFromEitherCompletedStatus(TicketStatus status)
    {
        var ticket = Create(); ticket.ChangeStatus(TicketStatus.Resolved); ticket.ChangeStatus(TicketStatus.Closed);
        Assert.True(ticket.ChangeStatus(status)); Assert.Null(ticket.ResolvedAt); Assert.Null(ticket.ClosedAt);
    }
    [Fact]
    public void PriorityAndAssignmentOnlyChangeOnActualUpdateAndValidateBeforeMutation()
    {
        var ticket = Create(); Assert.False(ticket.ChangePriority(TicketPriority.Normal)); Assert.False(ticket.Assign(null)); Assert.Null(ticket.UpdatedAt);
        foreach (var priority in Enum.GetValues<TicketPriority>()) { ticket.ChangePriority(priority); var date = ticket.UpdatedAt; Assert.False(ticket.ChangePriority(priority)); Assert.Equal(date, ticket.UpdatedAt); }
        var id = Guid.NewGuid(); Assert.True(ticket.Assign(id)); var updated = ticket.UpdatedAt;
        Assert.False(ticket.Assign(id)); Assert.Equal(updated, ticket.UpdatedAt);
        Assert.Throws<ArgumentException>(() => ticket.Assign(Guid.Empty)); Assert.Equal(id, ticket.AssignedToId);
        Assert.Throws<ArgumentOutOfRangeException>(() => ticket.ChangeStatus((TicketStatus)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => ticket.ChangePriority((TicketPriority)999));
        Assert.Equal(updated, ticket.UpdatedAt); Assert.True(ticket.Assign(null)); Assert.Null(ticket.AssignedToId);
    }
    [Theory]
    [InlineData(null)] [InlineData("")] [InlineData("1")] [InlineData("resolved")] [InlineData("Resolved ")] [InlineData("Resolved, Closed")] [InlineData("Unknown")]
    public void RejectsNoncanonicalStatusAndPriority(string? value)
    {
        Assert.Contains("Status", new ChangeTicketStatusRequest(value, 1).Validate());
        Assert.Contains("Priority", new ChangeTicketPriorityRequest(value, 1).Validate());
    }
    [Fact]
    public void CanonicalMutationsRequirePositiveVersionAndAssigneeUuid()
    {
        foreach (var status in Enum.GetNames<TicketStatus>()) Assert.Empty(new ChangeTicketStatusRequest(status, uint.MaxValue).Validate());
        foreach (var priority in Enum.GetNames<TicketPriority>()) Assert.Empty(new ChangeTicketPriorityRequest(priority, 1).Validate());
        Assert.Contains("Version", new ChangeTicketStatusRequest("New", 0).Validate());
        Assert.Contains("Version", new ChangeTicketPriorityRequest("Normal", 0).Validate());
        Assert.Equal(2, new AssignTicketRequest(Guid.Empty, 0).Validate().Count);
        Assert.Empty(new AssignTicketRequest(null, 1).Validate()); Assert.Empty(new AssignTicketRequest(Guid.NewGuid(), 1).Validate());
    }
    [Theory]
    [InlineData(0,20)] [InlineData(-1,20)] [InlineData(1000001,20)] [InlineData(1,0)] [InlineData(1,101)]
    public void InvalidPaginationIsRejected(int page, int size) => Assert.NotEmpty(new TicketListQuery(page, size).Validate());
    [Fact]
    public void FiltersRejectInvalidValuesWithoutChangingSearchLiterals()
    {
        Assert.Empty(new TicketListQuery().Validate()); Assert.Empty(new TicketListQuery(1000000,100).Validate());
        foreach (var status in Enum.GetNames<TicketStatus>()) Assert.Empty(new TicketListQuery(Status:status).Validate());
        foreach (var category in Enum.GetNames<TicketCategory>()) Assert.Empty(new TicketListQuery(Category:category).Validate());
        Assert.Equal(4, new TicketListQuery(Search: "bad\0", Status: "new", Category: "0", ClassroomId: "bad").Validate().Count);
        Assert.Contains("ClassroomId", new TicketListQuery(ClassroomId: Guid.Empty.ToString()).Validate());
        Assert.Contains("Search", new TicketListQuery(Search: new string('x', 201)).Validate());
        Assert.Null(new TicketListQuery(Search: " ").SearchText);
        Assert.Equal("%_\\", new TicketListQuery(Search: " %_\\ ").SearchText);
        Assert.Empty(new TicketListQuery(ClassroomId: Guid.NewGuid().ToString()).Validate());
    }
}
