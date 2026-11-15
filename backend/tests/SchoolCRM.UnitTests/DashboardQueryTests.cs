using Microsoft.EntityFrameworkCore;
using SchoolCRM.Application.Dashboard;
using SchoolCRM.Application.Tasks;
using SchoolCRM.Infrastructure.Dashboard;
using SchoolCRM.Infrastructure.Persistence;
using Xunit;

namespace SchoolCRM.UnitTests;

public sealed class DashboardQueryTests
{
    private static AppDbContext Context()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=schoolcrm-dashboard;Username=schoolcrm;Password=schoolcrm")
            .Options;
        return new AppDbContext(options);
    }

    private static DashboardService Service(AppDbContext db) =>
        new(db, new SchoolCalendar(TimeProvider.System, TimeZoneInfo.Utc));

    [Fact]
    public void UnifiedWorkIsTranslatedToUnionAllWithTheCompleteOrder()
    {
        using var db = Context();
        var adminId = Guid.NewGuid();
        var (tickets, tasks) = Service(db).WorkSides(adminId, criticalOnly: false);
        var sql = DashboardService.Ordered(tickets.Concat(tasks)).ToQueryString();
        Assert.Contains("UNION ALL", sql);
        // The order is the priority rank, the earliest deadline, the newest items and the kind as the last tie-breaker.
        var order = sql[(sql.IndexOf("ORDER BY", StringComparison.Ordinal))..];
        Assert.True(order.IndexOf("\"PriorityRank\"", StringComparison.Ordinal) < order.IndexOf("\"DueDate\"", StringComparison.Ordinal));
        Assert.True(order.IndexOf("\"DueDate\"", StringComparison.Ordinal) < order.IndexOf("\"CreatedAt\"", StringComparison.Ordinal));
        Assert.Contains("\"CreatedAt\" DESC", order);
        Assert.Contains("\"Id\" DESC", order);
        Assert.Contains("\"Kind\"", order);
        // Only the assignments of the current administrator are visible.
        Assert.Contains("\"AssignedToId\" = ", sql);
        Assert.Equal(1, sql.Split("UNION ALL", StringSplitOptions.None).Length - 1);
    }

    [Fact]
    public void UnifiedWorkKeepsTheActiveFilterAndTheKindFilter()
    {
        using var db = Context();
        var adminId = Guid.NewGuid();
        var (tickets, tasks) = Service(db).WorkSides(adminId, criticalOnly: false);
        Assert.Contains("\"Status\" IN (", tickets.ToQueryString());
        Assert.Contains("\"Status\" IN (", tasks.ToQueryString());
        var critical = Service(db).WorkSides(adminId, criticalOnly: true);
        Assert.Contains("\"Priority\" = 'Critical'", critical.Tickets.ToQueryString());
        Assert.Contains("\"Priority\" = 'Critical'", critical.Tasks.ToQueryString());
    }

    [Fact]
    public void AuditHistoryIsTranslatedToUnionAllAndLimitsTasksToOwnAssignments()
    {
        using var db = Context();
        var adminId = Guid.NewGuid();
        var (tickets, tasks) = Service(db).AuditSides(adminId);
        var sql = tickets.Concat(tasks).ToQueryString();
        Assert.Contains("UNION ALL", sql);
        // Every ticket is visible, an assignment only while it is addressed to the current administrator.
        Assert.DoesNotContain("\"AssignedToId\"", tickets.ToQueryString());
        Assert.Contains("\"AssignedToId\" = ", tasks.ToQueryString());
        Assert.Contains("\"TicketHistoryEntries\"", sql);
        Assert.Contains("\"TaskHistoryEntries\"", sql);
    }

    [Fact]
    public void AuditHistoryUsesTheEventIdAsTheStableOrderAndKeepsTheServerLimit()
    {
        using var db = Context();
        var (tickets, tasks) = Service(db).AuditSides(Guid.NewGuid());
        var sql = tickets.Concat(tasks)
            .OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.EventId).ThenBy(r => r.Kind)
            .Skip(20).Take(20).ToQueryString();
        Assert.Contains("UNION ALL", sql);
        var order = sql[(sql.IndexOf("ORDER BY", StringComparison.Ordinal))..];
        Assert.Contains("\"CreatedAt\" DESC", order);
        Assert.Contains("\"EventId\" DESC", order);
        Assert.Contains("\"Kind\"", order);
        Assert.True(order.IndexOf("\"CreatedAt\" DESC", StringComparison.Ordinal)
            < order.IndexOf("\"EventId\" DESC", StringComparison.Ordinal));
        // The page is cut by the database, the rows are never loaded and sorted in memory.
        Assert.Contains("LIMIT", sql);
        Assert.Contains("OFFSET", sql);
    }

    [Theory]
    [InlineData(0, 20, null, "Page")]
    [InlineData(1, 0, null, "PageSize")]
    [InlineData(1, 101, null, "PageSize")]
    [InlineData(1, 20, "other", "Kind")]
    [InlineData(1, 20, "tickets", "Kind")]
    public void WorkQueryRejectsInvalidParameters(int page, int pageSize, string? kind, string field)
    {
        var errors = new DashboardWorkQuery(page, pageSize, kind).Validate();
        Assert.Contains(field, errors.Keys);
    }

    [Theory]
    [InlineData(1, 20, null)]
    [InlineData(0, 20, "Page")]
    [InlineData(1, 0, "PageSize")]
    [InlineData(1, 101, "PageSize")]
    public void HistoryQueryRejectsInvalidParameters(int page, int pageSize, string? field)
    {
        var errors = new DashboardHistoryQuery(page, pageSize).Validate();
        if (field is null) Assert.Empty(errors); else Assert.Contains(field, errors.Keys);
    }

    [Fact]
    public void WorkQueryAcceptsTheAllowedKinds()
    {
        Assert.Empty(new DashboardWorkQuery(1, 20, "all").Validate());
        Assert.Empty(new DashboardWorkQuery(1, 20, "ticket").Validate());
        Assert.Empty(new DashboardWorkQuery(1, 20, "task").Validate());
        Assert.Empty(new DashboardWorkQuery(1, 20, null).Validate());
    }
}
