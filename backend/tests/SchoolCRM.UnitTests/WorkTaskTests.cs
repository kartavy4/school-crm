using SchoolCRM.Application.Tasks;
using SchoolCRM.Domain.Tasks;
using Xunit;
using WorkTaskStatus = SchoolCRM.Domain.Tasks.TaskStatus;

namespace SchoolCRM.UnitTests;

public sealed class WorkTaskTests
{
    private static CreateWorkTaskRequest Input => new(" Название ", " Описание\r\nВторая\tстрока ", Guid.NewGuid(), "High", new DateOnly(2026, 1, 1), null);
    [Fact]
    public void CreationTrimsAndSetsServerOwnedFieldsWithoutPublicSetters()
    {
        var input = Input; var author = Guid.NewGuid(); var equipment = Guid.NewGuid(); var before = DateTime.UtcNow;
        var task = WorkTask.Create(input.Title, input.Description, author, input.AssignedToId, input.GetPriority(), input.DueDate!.Value, equipment);
        Assert.NotEqual(Guid.Empty, task.Id); Assert.Equal("Название", task.Title); Assert.Equal(input.Description!.Trim(), task.Description);
        Assert.Equal(author, task.CreatedById); Assert.Equal(input.AssignedToId, task.AssignedToId); Assert.Equal(equipment, task.EquipmentId);
        Assert.Equal(TaskPriority.High, task.Priority); Assert.Equal(WorkTaskStatus.New, task.Status); Assert.Equal(input.DueDate, task.DueDate);
        Assert.Equal(DateTimeKind.Utc, task.CreatedAt.Kind); Assert.InRange(task.CreatedAt, before, DateTime.UtcNow);
        Assert.Null(task.UpdatedAt); Assert.Null(task.CompletedAt);
        Assert.All(typeof(WorkTask).GetProperties(), property => Assert.False(property.SetMethod?.IsPublic));
        Assert.Equal(new[] { "AssignedToId", "Description", "DueDate", "EquipmentId", "Priority", "Title" }, typeof(CreateWorkTaskRequest).GetProperties().Select(p => p.Name).Order());
    }
    [Theory]
    [InlineData(null)] [InlineData("")] [InlineData(" \t ")] [InlineData("x\0")] [InlineData("x\n")]
    [InlineData("x\t")] [InlineData("x\u007f")] [InlineData("x\u0085")]
    public void InvalidTitleIsRejected(string? title)
    {
        Assert.Contains("Title", (Input with { Title = title }).Validate(Guid.NewGuid()));
        Assert.Throws<ArgumentException>(() => WorkTask.Create(title, null, Guid.NewGuid(), Guid.NewGuid(), TaskPriority.Low, new(2026, 1, 1)));
    }
    [Theory]
    [InlineData(null)] [InlineData("")] [InlineData(" \r\n\t ")]
    public void OptionalDescriptionBecomesNull(string? description)
    {
        var task = WorkTask.Create("a", description, Guid.NewGuid(), Guid.NewGuid(), TaskPriority.Normal, new(2020, 1, 1));
        Assert.Null(task.Description); Assert.Null(task.EquipmentId);
    }
    [Theory]
    [InlineData("x\0")] [InlineData("x\u0001")] [InlineData("x\u007f")] [InlineData("x\u0085")]
    public void DescriptionRejectsOtherControlCharacters(string text) => Assert.Contains("Description", (Input with { Description = text }).Validate(Guid.NewGuid()));
    [Fact]
    public void LimitsRequiredIdsAndRequiredDateAreValidated()
    {
        var valid = Input with { Title = " " + new string('я', 200) + " ", Description = " " + new string('я', 4000) + " " };
        Assert.Empty(valid.Validate(Guid.NewGuid()));
        var invalid = valid with { Title = new string('я', 201), Description = new string('я', 4001), AssignedToId = Guid.Empty, EquipmentId = Guid.Empty, Priority = "unknown", DueDate = null };
        Assert.Equal(7, invalid.Validate(Guid.Empty).Count);
    }
    [Theory]
    [InlineData("Low")] [InlineData("Normal")] [InlineData("High")] [InlineData("Critical")]
    public void AllPrioritiesAndPastDatesAreSupported(string priority)
    {
        var input = Input with { Priority = priority };
        Assert.Empty(input.Validate(Guid.NewGuid()));
        Assert.Equal(priority, WorkTask.Create("a", null, Guid.NewGuid(), input.AssignedToId, input.GetPriority(), new(2000, 1, 1)).Priority.ToString());
    }
    [Theory]
    [InlineData(null)] [InlineData("")] [InlineData("0")] [InlineData("-1")] [InlineData("normal")] [InlineData("Normal ")] [InlineData("Normal, High")]
    public void OnlyCanonicalPriorityNamesAreAccepted(string? priority) => Assert.Contains("Priority", (Input with { Priority = priority }).Validate(Guid.NewGuid()));
    [Fact]
    public void DomainRejectsUndefinedEnumAndAcceptsCalendarBoundaries()
    {
        Assert.Throws<ArgumentException>(() => WorkTask.Create("a", null, Guid.NewGuid(), Guid.NewGuid(), (TaskPriority)99, new(2026, 1, 1)));
        foreach (var date in new[] { DateOnly.MinValue, DateOnly.MaxValue })
            Assert.Equal(date, WorkTask.Create("a", null, Guid.NewGuid(), Guid.NewGuid(), TaskPriority.Low, date).DueDate);
        Assert.Equal(new[] { "New", "InProgress", "Blocked", "Completed", "Cancelled" }, Enum.GetNames<WorkTaskStatus>());
    }
}
