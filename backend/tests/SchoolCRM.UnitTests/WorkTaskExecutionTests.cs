using SchoolCRM.Application.Tasks;
using SchoolCRM.Domain.Tasks;
using SchoolCRM.Infrastructure.Tasks;
using Xunit;
using Status = SchoolCRM.Domain.Tasks.TaskStatus;

namespace SchoolCRM.UnitTests;

public sealed class WorkTaskExecutionTests
{
    public static IEnumerable<object[]> Transitions => from current in Enum.GetValues<Status>() from next in Enum.GetValues<Status>() select new object[] { current, next };
    [Theory, MemberData(nameof(Transitions))]
    public void TransitionMatrixPreservesManagerFieldsAndUtcTimes(Status current, Status next)
    {
        var task = WorkTask.Create("Название", "Описание", Guid.NewGuid(), Guid.NewGuid(), TaskPriority.High, new(2026, 11, 1), Guid.NewGuid());
        typeof(WorkTask).GetProperty(nameof(WorkTask.Status))!.SetValue(task, current);
        var before = (task.CreatedAt, task.Title, task.Description, task.CreatedById, task.AssignedToId, task.Priority, task.DueDate, task.EquipmentId);
        var time = new DateTime(2026, 11, 2, 10, 0, 0, DateTimeKind.Utc);
        var completed = current == Status.Completed ? time.AddDays(-1) : (DateTime?)null;
        typeof(WorkTask).GetProperty(nameof(WorkTask.CompletedAt))!.SetValue(task, completed);
        var allowed = current switch
        {
            Status.New => next is Status.InProgress or Status.Blocked or Status.Completed,
            Status.InProgress => next is Status.Blocked or Status.Completed,
            Status.Blocked => next is Status.InProgress or Status.Completed,
            _ => false
        };
        var expected = next != Status.Cancelled && current == next ? WorkTaskStatusChange.Unchanged
            : allowed ? WorkTaskStatusChange.Changed : WorkTaskStatusChange.InvalidTransition;
        Assert.Equal(expected, task.ChangeStatus(next, time));
        Assert.Equal(expected == WorkTaskStatusChange.Changed ? next : current, task.Status);
        Assert.Equal(expected == WorkTaskStatusChange.Changed ? time : null, task.UpdatedAt);
        Assert.Equal(expected == WorkTaskStatusChange.Changed && next == Status.Completed ? time : completed, task.CompletedAt);
        Assert.Equal(before, (task.CreatedAt, task.Title, task.Description, task.CreatedById, task.AssignedToId, task.Priority, task.DueDate, task.EquipmentId));
        if (allowed) { Assert.Equal(DateTimeKind.Utc, task.UpdatedAt!.Value.Kind); Assert.Equal(WorkTaskStatusChange.Unchanged, task.ChangeStatus(next, time.AddHours(1))); Assert.Equal(time, task.UpdatedAt); }
    }
    [Fact]
    public void NonUtcAndUndefinedStatusCannotChangeTask()
    {
        var task = WorkTask.Create("a", null, Guid.NewGuid(), Guid.NewGuid(), TaskPriority.Normal, new(2026, 1, 1));
        Assert.Equal(WorkTaskStatusChange.InvalidTransition, task.ChangeStatus((Status)99, DateTime.UtcNow));
        Assert.Throws<ArgumentException>(() => task.ChangeStatus(Status.InProgress, DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Unspecified)));
        Assert.Equal(Status.New, task.Status); Assert.Null(task.UpdatedAt);
    }
    [Theory]
    [InlineData("2026-11-01T18:59:59Z", "2026-11-01")]
    [InlineData("2026-11-01T19:00:00Z", "2026-11-02")]
    [InlineData("2026-11-01T23:59:59Z", "2026-11-02")]
    public void SchoolMidnightDoesNotUseContainerZone(string utc, string today)
    {
        var clock = new FixedClock(DateTimeOffset.Parse(utc));
        var calendar = new SchoolCalendar(clock, TimeZoneInfo.FindSystemTimeZoneById("Asia/Yekaterinburg"));
        Assert.Equal(DateOnly.Parse(today), calendar.Today); Assert.Equal(clock.GetUtcNow().UtcDateTime, calendar.UtcNow); Assert.Equal(DateTimeKind.Utc, calendar.UtcNow.Kind);
    }
    [Theory]
    [InlineData("priority=normal")] [InlineData("priority=0")] [InlineData("priority=")]
    [InlineData("dueFrom=2026-02-30")] [InlineData("dueFrom=2026-1-01")] [InlineData("dueFrom=")]
    [InlineData("dueTo=tomorrow")] [InlineData("sort=CreatedDesc")] [InlineData("sort=")]
    public void QueryValidationIsStrict(string pair)
    {
        var parts = pair.Split('=');
        var query = parts[0] switch { "priority" => new WorkTaskListQuery(Priority: parts[1]), "dueFrom" => new(DueFrom: parts[1]), "dueTo" => new(DueTo: parts[1]), _ => new(Sort: parts[1]) };
        Assert.NotEmpty(query.Validate());
    }
    [Fact]
    public void RangeAndAllowedQueryValues()
    {
        Assert.NotEmpty(new WorkTaskListQuery(DueFrom: "2026-11-02", DueTo: "2026-11-01").Validate());
        foreach (var priority in Enum.GetNames<TaskPriority>())
        foreach (var sort in new[] { "createdDesc", "urgency" })
            Assert.Empty(new WorkTaskListQuery(Priority: priority, DueFrom: "0001-01-01", DueTo: "9999-12-31", Sort: sort, OverdueOnly: true).Validate());
    }
    [Theory]
    [InlineData(null)] [InlineData("")] [InlineData("0")] [InlineData("inProgress")] [InlineData("InProgress ")] [InlineData("Cancelled")] [InlineData("New, Completed")]
    public void UpdateRequiresCanonicalStatusAndVersion(string? status) => Assert.NotEmpty(new ChangeWorkTaskStatusRequest(status, 1).Validate());
    [Fact]
    public void VersionIsRequired() => Assert.Contains("Version", new ChangeWorkTaskStatusRequest("Completed", 0).Validate());
    [Theory]
    [InlineData(Status.New, true)]
    [InlineData(Status.InProgress, true)]
    [InlineData(Status.Blocked, true)]
    [InlineData(Status.Completed, false)]
    [InlineData(Status.Cancelled, false)]
    public void OverdueStartsTheDayAfterTheDeadlineWithoutChangingTheTask(Status status, bool active)
    {
        var deadline = new DateOnly(2026, 11, 2);
        var task = Sample(deadline, TaskPriority.Normal, status);
        var original = (task.Status, task.DueDate, task.CreatedAt, task.UpdatedAt, task.CompletedAt);
        var tasks = new[] { task }.AsQueryable();
        Assert.False(WorkTaskSchedule.For(tasks, deadline.AddDays(-1)).Single().IsOverdue);
        Assert.False(WorkTaskSchedule.For(tasks, deadline).Single().IsOverdue);
        Assert.Equal(active, WorkTaskSchedule.For(tasks, deadline.AddDays(1)).Single().IsOverdue);
        Assert.Equal(original, (task.Status, task.DueDate, task.CreatedAt, task.UpdatedAt, task.CompletedAt));
    }

    [Fact]
    public void UrgencyOrdersActiveAndTerminalGroupsAndBreaksTiesAcrossPages()
    {
        var today = new DateOnly(2026, 11, 2);
        var yesterday = today.AddDays(-1);
        var critical = Sample(yesterday, TaskPriority.Critical);
        var high = Sample(yesterday, TaskPriority.High);
        var tie = Sample(yesterday, TaskPriority.High);
        var active = Sample(today, TaskPriority.Low, Status.Blocked);
        var closed = Sample(yesterday.AddDays(-1), TaskPriority.Critical, Status.Completed);
        var cancelled = Sample(today, TaskPriority.Normal, Status.Cancelled);
        var rows = WorkTaskSchedule.For(new[] { active, closed, high, cancelled, critical, tie }.AsQueryable(), today);
        var expected = new[] { critical.Id }.Concat(new[] { high.Id, tie.Id }.OrderDescending())
            .Concat([active.Id, closed.Id, cancelled.Id]).ToArray();
        var sorted = rows.Sort("urgency").Select(r => r.Task.Id);
        Assert.Equal(expected[..2], sorted.Take(2));
        Assert.Equal(expected[2..], sorted.Skip(2));
        var filtered = rows.Filter(new(Priority: "High", DueFrom: "2026-11-01", DueTo: "2026-11-01", OverdueOnly: true));
        Assert.Equal(expected[1..3], filtered.Sort("urgency").Select(r => r.Task.Id));
        Assert.Equal(new[] { active.Id }, rows.Filter(new(DueFrom: "2026-11-02", Priority: "Low")).Select(r => r.Task.Id));
        Assert.DoesNotContain(closed.Id, rows.Filter(new(OverdueOnly: true)).Select(r => r.Task.Id));
    }

    private static WorkTask Sample(DateOnly due, TaskPriority priority, Status status = Status.New)
    {
        var task = WorkTask.Create("Тест", null, Guid.NewGuid(), Guid.NewGuid(), priority, due);
        typeof(WorkTask).GetProperty(nameof(WorkTask.Status))!.SetValue(task, status);
        typeof(WorkTask).GetProperty(nameof(WorkTask.CreatedAt))!.SetValue(task, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        return task;
    }
    private sealed class FixedClock(DateTimeOffset value) : TimeProvider { public override DateTimeOffset GetUtcNow() => value; }
}
