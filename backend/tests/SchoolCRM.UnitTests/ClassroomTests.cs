using SchoolCRM.Application.Classrooms;
using SchoolCRM.Domain.Classrooms;
using Xunit;

namespace SchoolCRM.UnitTests;

public sealed class ClassroomTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void NumberIsRequired(string? number)
    {
        Assert.Contains("Number", new CreateClassroomRequest(number, null, null, null).Validate());
        Assert.Throws<ArgumentException>(() => Classroom.Create(number, null, null, null));
    }

    [Theory]
    [InlineData("  301А  ", "301А")]
    [InlineData("0101", "0101")]
    [InlineData("ЛАБ-1", "ЛАБ-1")]
    [InlineData("№ 1/Б", "№ 1/Б")]
    public void NumberPreservesReasonableDesignationsAndLeadingZeroes(string input, string expected)
    {
        var classroom = Classroom.Create(input, "  ", null, "  ");
        Assert.Equal(expected, classroom.Number);
        Assert.Null(classroom.Name);
        Assert.Null(classroom.Description);
        Assert.Null(classroom.UpdatedAt);
        Assert.Equal(DateTimeKind.Utc, classroom.CreatedAt.Kind);
    }

    [Theory]
    [InlineData(-2147483648)]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2147483647)]
    [InlineData(null)]
    public void FloorAcceptsAnyNullableInteger(int? floor)
        => Assert.Equal(floor, Classroom.Create("101", null, floor, null).Floor);

    [Fact]
    public void LengthLimitsAreSharedAndApplyAfterTrim()
    {
        var valid = new CreateClassroomRequest(" " + new string('x', Classroom.NumberMaxLength) + " ",
            new string('x', Classroom.NameMaxLength), 0, new string('x', Classroom.DescriptionMaxLength));
        Assert.Empty(valid.Validate());
        Assert.Contains("Number", (valid with { Number = new string('x', 33) }).Validate());
        Assert.Contains("Name", (valid with { Name = new string('x', 201) }).Validate());
        Assert.Contains("Description", (valid with { Description = new string('x', 2001) }).Validate());
        Assert.Contains("Number", (valid with { Number = "10\0" }).Validate());
        Assert.Contains("Description", (valid with { Description = "bad\0" }).Validate());
    }

    [Fact]
    public void UpdatesValidateBeforeChangingStateAndNoOpPreservesTimestamp()
    {
        var classroom = Classroom.Create("101", "Имя", 0, "Две\nстроки");
        classroom.Update(" 101 ", " Имя ", 0, " Две\nстроки ");
        Assert.Null(classroom.UpdatedAt);
        Assert.Throws<ArgumentException>(() => classroom.Update(" ", null, 1, null));
        Assert.Equal("101", classroom.Number);
        classroom.Update("0101", null, -1, null);
        Assert.Equal("0101", classroom.Number);
        Assert.Equal(DateTimeKind.Utc, classroom.UpdatedAt!.Value.Kind);
        Assert.True(classroom.UpdatedAt >= classroom.CreatedAt);
    }

    [Theory]
    [InlineData(0, 20, false)]
    [InlineData(-1, 20, false)]
    [InlineData(1000001, 20, false)]
    [InlineData(1, 0, false)]
    [InlineData(1, 101, false)]
    [InlineData(1, 1, true)]
    [InlineData(1000000, 100, true)]
    public void PaginationIsBounded(int page, int size, bool valid)
        => Assert.Equal(valid, new ClassroomListQuery(page, size).Validate().Count == 0);

    [Fact]
    public void SearchIsBoundedAndRejectsControlCharacters()
    {
        Assert.Empty(new ClassroomListQuery(Search: new string('x', 256)).Validate());
        Assert.Contains("Search", new ClassroomListQuery(Search: new string('x', 257)).Validate());
        Assert.Contains("Search", new ClassroomListQuery(Search: "a\n").Validate());
    }
}
