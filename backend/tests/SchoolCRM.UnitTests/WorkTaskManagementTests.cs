using SchoolCRM.Application.Tasks;
using SchoolCRM.Domain.Tasks;
using Xunit;
using Status = SchoolCRM.Domain.Tasks.TaskStatus;

namespace SchoolCRM.UnitTests;

public sealed class WorkTaskManagementTests
{
    private static readonly DateTime Utc = new(2026, 11, 14, 8, 0, 0, DateTimeKind.Utc);

    private static WorkTask Sample(Status status = Status.New, TaskPriority priority = TaskPriority.Normal,
        DateOnly? due = null, Guid? assignee = null)
    {
        var task = WorkTask.Create("Поручение", "Описание", Guid.NewGuid(), assignee ?? Guid.NewGuid(), priority, due ?? new(2026, 12, 1));
        typeof(WorkTask).GetProperty(nameof(WorkTask.Status))!.SetValue(task, status);
        return task;
    }

    [Fact]
    public void ManagementChangesOnlyPriorityDeadlineAndAssignee()
    {
        var task = Sample();
        var assignee = Guid.NewGuid();
        var change = task.UpdateManagement(TaskPriority.Critical, new DateOnly(2026, 12, 20), assignee, Utc);
        Assert.True(change.PriorityChanged); Assert.True(change.DueDateChanged); Assert.True(change.AssigneeChanged);
        Assert.True(change.AnyChanged);
        Assert.Equal(TaskPriority.Critical, task.Priority); Assert.Equal(new DateOnly(2026, 12, 20), task.DueDate);
        Assert.Equal(assignee, task.AssignedToId); Assert.Equal(Utc, task.UpdatedAt);
        Assert.Equal("Поручение", task.Title); Assert.Equal("Описание", task.Description);
        Assert.Equal(Status.New, task.Status); Assert.Null(task.CompletedAt);
    }

    [Fact]
    public void ManagementNoOpKeepsTheRecordUntouched()
    {
        var task = Sample();
        var change = task.UpdateManagement(TaskPriority.Normal, new DateOnly(2026, 12, 1), task.AssignedToId, Utc);
        Assert.False(change.AnyChanged); Assert.False(change.PriorityChanged); Assert.False(change.DueDateChanged); Assert.False(change.AssigneeChanged);
        Assert.Null(task.UpdatedAt); Assert.Equal(Status.New, task.Status);
    }

    [Fact]
    public void ManagementRejectsInvalidInput()
    {
        var task = Sample();
        Assert.Throws<ArgumentOutOfRangeException>(() => task.UpdateManagement((TaskPriority)99, new DateOnly(2026, 12, 1), Guid.NewGuid(), Utc));
        Assert.Throws<ArgumentException>(() => task.UpdateManagement(TaskPriority.High, new DateOnly(2026, 12, 1), Guid.Empty, Utc));
        Assert.Throws<ArgumentException>(() => task.UpdateManagement(TaskPriority.High, new DateOnly(2026, 12, 1), Guid.NewGuid(), DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Unspecified)));
        Assert.Equal(TaskPriority.Normal, task.Priority); Assert.Null(task.UpdatedAt);
    }

    [Fact]
    public void ManagementKeepsCompletedAssignmentCompleted()
    {
        var task = Sample(Status.Completed);
        typeof(WorkTask).GetProperty(nameof(WorkTask.CompletedAt))!.SetValue(task, Utc.AddDays(-1));
        task.UpdateManagement(TaskPriority.Critical, new DateOnly(2026, 12, 20), Guid.NewGuid(), Utc);
        Assert.Equal(Status.Completed, task.Status); Assert.Equal(Utc.AddDays(-1), task.CompletedAt);
    }

    [Theory]
    [InlineData(Status.New, WorkTaskCancelOutcome.Changed)]
    [InlineData(Status.InProgress, WorkTaskCancelOutcome.Changed)]
    [InlineData(Status.Blocked, WorkTaskCancelOutcome.Changed)]
    [InlineData(Status.Completed, WorkTaskCancelOutcome.InvalidTransition)]
    [InlineData(Status.Cancelled, WorkTaskCancelOutcome.Unchanged)]
    public void CancelMatrixFollowsTheAssignmentState(Status current, WorkTaskCancelOutcome expected)
    {
        var task = Sample(current);
        var outcome = task.Cancel(Utc);
        Assert.Equal(expected, outcome);
        if (expected == WorkTaskCancelOutcome.Changed)
        {
            Assert.Equal(Status.Cancelled, task.Status); Assert.Equal(Utc, task.UpdatedAt); Assert.Null(task.CompletedAt);
        }
        else
        {
            Assert.Equal(current, task.Status); Assert.Null(task.UpdatedAt);
        }
    }

    [Fact]
    public void CancelKeepsTheCompletionDateOfACompletedAssignment()
    {
        var task = Sample(Status.Completed);
        typeof(WorkTask).GetProperty(nameof(WorkTask.CompletedAt))!.SetValue(task, Utc.AddDays(-2));
        Assert.Equal(WorkTaskCancelOutcome.InvalidTransition, task.Cancel(Utc));
        Assert.Equal(Utc.AddDays(-2), task.CompletedAt); Assert.Null(task.UpdatedAt);
    }

    [Fact]
    public void CancelRequiresServerUtcTime()
    {
        var task = Sample();
        Assert.Throws<ArgumentException>(() => task.Cancel(DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Unspecified)));
        Assert.Equal(Status.New, task.Status);
    }

    [Fact]
    public void HistoryEventsCarryOnlyTheirOwnTypedValues()
    {
        var taskId = Guid.NewGuid(); var actor = Guid.NewGuid();
        var created = TaskHistoryEntry.Created(taskId, actor, Utc);
        Assert.Equal(TaskHistoryEventType.Created, created.EventType); Assert.Equal(Utc, created.CreatedAt);
        Assert.Null(created.OldStatus); Assert.Null(created.NewStatus); Assert.Null(created.OldPriority); Assert.Null(created.NewDueDate); Assert.Null(created.NewAssigneeId);

        var priority = TaskHistoryEntry.PriorityChanged(taskId, actor, TaskPriority.Low, TaskPriority.High, Utc)!;
        Assert.Equal(TaskHistoryEventType.PriorityChanged, priority.EventType);
        Assert.Equal(TaskPriority.Low, priority.OldPriority); Assert.Equal(TaskPriority.High, priority.NewPriority);
        Assert.Null(priority.OldStatus); Assert.Null(priority.OldDueDate); Assert.Null(priority.OldAssigneeId);

        var due = TaskHistoryEntry.DueDateChanged(taskId, actor, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 9), Utc)!;
        Assert.Equal(TaskHistoryEventType.DueDateChanged, due.EventType);
        Assert.Equal(new DateOnly(2026, 12, 1), due.OldDueDate); Assert.Equal(new DateOnly(2026, 12, 9), due.NewDueDate);
        Assert.Null(due.OldPriority); Assert.Null(due.OldAssigneeId);

        var assignee = TaskHistoryEntry.AssigneeChanged(taskId, actor, Guid.NewGuid(), Guid.NewGuid(), Utc)!;
        Assert.Equal(TaskHistoryEventType.AssigneeChanged, assignee.EventType);
        Assert.NotNull(assignee.OldAssigneeId); Assert.NotNull(assignee.NewAssigneeId);
        Assert.Null(assignee.OldStatus); Assert.Null(assignee.OldPriority); Assert.Null(assignee.OldDueDate);

        Assert.Equal(TaskHistoryEventType.StatusChanged, TaskHistoryEntry.StatusChanged(taskId, actor, Status.New, Status.InProgress, Utc)!.EventType);
        Assert.Equal(TaskHistoryEventType.Completed, TaskHistoryEntry.StatusChanged(taskId, actor, Status.InProgress, Status.Completed, Utc)!.EventType);
        var cancelled = TaskHistoryEntry.StatusChanged(taskId, actor, Status.Blocked, Status.Cancelled, Utc)!;
        Assert.Equal(TaskHistoryEventType.Cancelled, cancelled.EventType);
        Assert.Equal(Status.Blocked, cancelled.OldStatus); Assert.Equal(Status.Cancelled, cancelled.NewStatus);
    }

    [Fact]
    public void HistoryEventsAreNotCreatedForUnchangedValues()
    {
        var taskId = Guid.NewGuid(); var actor = Guid.NewGuid(); var assignee = Guid.NewGuid();
        Assert.Null(TaskHistoryEntry.PriorityChanged(taskId, actor, TaskPriority.High, TaskPriority.High, Utc));
        Assert.Null(TaskHistoryEntry.DueDateChanged(taskId, actor, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 1), Utc));
        Assert.Null(TaskHistoryEntry.AssigneeChanged(taskId, actor, assignee, assignee, Utc));
        Assert.Null(TaskHistoryEntry.StatusChanged(taskId, actor, Status.New, Status.New, Utc));
    }

    [Fact]
    public void HistoryEventsRequireIdentifiersAndUtcTime()
    {
        Assert.Throws<ArgumentException>(() => TaskHistoryEntry.Created(Guid.Empty, Guid.NewGuid(), Utc));
        Assert.Throws<ArgumentException>(() => TaskHistoryEntry.Created(Guid.NewGuid(), Guid.Empty, Utc));
        Assert.Throws<ArgumentException>(() => TaskHistoryEntry.PriorityChanged(Guid.NewGuid(), Guid.NewGuid(), TaskPriority.Low, TaskPriority.High, DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Unspecified)));
    }

    [Fact]
    public void ManagementRequestAcceptsOnlyTheThreeFieldsAndARealVersion()
    {
        Assert.Empty(new ManageWorkTaskRequest("High", new DateOnly(2026, 12, 1), Guid.NewGuid(), 7).Validate());
        Assert.Contains("Priority", new ManageWorkTaskRequest("high", new DateOnly(2026, 12, 1), Guid.NewGuid(), 7).Validate());
        Assert.Contains("Priority", new ManageWorkTaskRequest("0", new DateOnly(2026, 12, 1), Guid.NewGuid(), 7).Validate());
        Assert.Contains("DueDate", new ManageWorkTaskRequest("High", null, Guid.NewGuid(), 7).Validate());
        Assert.Contains("AssignedToId", new ManageWorkTaskRequest("High", new DateOnly(2026, 12, 1), null, 7).Validate());
        Assert.Contains("AssignedToId", new ManageWorkTaskRequest("High", new DateOnly(2026, 12, 1), Guid.Empty, 7).Validate());
        Assert.Contains("Version", new ManageWorkTaskRequest("High", new DateOnly(2026, 12, 1), Guid.NewGuid(), 0).Validate());
    }

    [Fact]
    public void CancelRequestRequiresOnlyAVersion()
    {
        Assert.Empty(new CancelWorkTaskRequest(3).Validate());
        Assert.Contains("Version", new CancelWorkTaskRequest(0).Validate());
    }

    [Fact]
    public void CommentTextIsTrimmedAndRejectsControlCharacters()
    {
        var taskId = Guid.NewGuid(); var author = Guid.NewGuid();
        var comment = TaskComment.Create(taskId, author, "  Текст\r\n\tстрока  ", Utc);
        Assert.Equal("Текст\r\n\tстрока", comment.Text); Assert.Equal(Utc, comment.CreatedAt); Assert.Equal(taskId, comment.TaskId);
        Assert.Empty(TaskComment.Validate("Текст"));
        Assert.Contains("Text", TaskComment.Validate("   "));
        Assert.Contains("Text", TaskComment.Validate(null));
        Assert.Contains("Text", TaskComment.Validate("текст\u0001"));
        Assert.Contains("Text", TaskComment.Validate(new string('я', 4001)));
        Assert.Throws<ArgumentException>(() => TaskComment.Create(taskId, author, " ", Utc));
        Assert.Throws<ArgumentException>(() => TaskComment.Create(taskId, author, "текст", DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Unspecified)));
    }
}
