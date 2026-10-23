using SchoolCRM.Application.Equipment;
using SchoolCRM.Domain.Equipment;
using Xunit;

namespace SchoolCRM.UnitTests;

public sealed class EquipmentListQueryTests
{
    [Theory]
    [InlineData(null, null)] [InlineData("", null)] [InlineData("   ", null)]
    [InlineData("  ПРИНТЕР 001-23  ", "ПРИНТЕР 001-23")]
    public void SearchIsTrimmedWithoutChangingContent(string? input, string? expected)
    {
        var query = new EquipmentListQuery(Search: input);
        Assert.Empty(query.Validate()); Assert.Equal(expected, query.SearchText);
    }

    [Fact]
    public void SearchLimitsAndControlsAreValidated()
    {
        Assert.Empty(new EquipmentListQuery(Search: " " + new string('я', 200) + " ").Validate());
        foreach (var search in new[] { new string('я', 201), "bad\0", "bad\n", "bad\t" })
            Assert.Contains("Search", new EquipmentListQuery(Search: search).Validate());
    }

    [Fact]
    public void CanonicalEnumsAreAcceptedAndOtherValuesRejected()
    {
        foreach (var type in Enum.GetNames<EquipmentType>()) Assert.Empty(new EquipmentListQuery(Type: type).Validate());
        foreach (var status in Enum.GetNames<EquipmentStatus>()) Assert.Empty(new EquipmentListQuery(Status: status).Validate());
        foreach (var value in new[] { "", "Unknown", "printer", "0", "Printer,Switch", " Active " })
        {
            Assert.Contains("Type", new EquipmentListQuery(Type: value).Validate());
            Assert.Contains("Status", new EquipmentListQuery(Status: value).Validate());
        }
    }

    [Fact]
    public void ClassroomAndBooleanValidationIncludesTheirConflict()
    {
        var id = Guid.NewGuid();
        var query = new EquipmentListQuery(ClassroomId: id.ToString(), WithoutClassroom: "false");
        Assert.Empty(query.Validate()); Assert.Equal(id, query.ClassroomKey); Assert.False(query.OnlyWithoutClassroom);
        Assert.True(new EquipmentListQuery(WithoutClassroom: "true").OnlyWithoutClassroom);
        foreach (var value in new[] { "", "bad", Guid.Empty.ToString() })
            Assert.Contains("ClassroomId", new EquipmentListQuery(ClassroomId: value).Validate());
        foreach (var value in new[] { "", "1", "yes" })
            Assert.Contains("WithoutClassroom", new EquipmentListQuery(WithoutClassroom: value).Validate());
        Assert.Contains("WithoutClassroom", (query with { WithoutClassroom = "true" }).Validate());
    }

    [Fact]
    public void SortAllowlistAndDefaultQueryPreserveExistingContract()
    {
        var query = new EquipmentListQuery();
        Assert.Equal(1, query.Page); Assert.Equal(20, query.PageSize); Assert.Null(query.SortBy);
        Assert.Null(query.SortDirection); Assert.Null(query.ClassroomKey); Assert.False(query.OnlyWithoutClassroom);
        Assert.Empty(query.Validate());
        foreach (var field in new[] { "createdAt", "name", "manufacturer", "model", "type", "status", "classroomNumber", "inventoryNumber" })
            foreach (var direction in new[] { "asc", "desc" })
                Assert.Empty(new EquipmentListQuery(SortBy: field, SortDirection: direction).Validate());
        foreach (var value in new[] { "", "Name", "passwordHash", "name desc;--" })
            Assert.Contains("SortBy", new EquipmentListQuery(SortBy: value).Validate());
        foreach (var value in new[] { "", "ASC", "random" })
            Assert.Contains("SortDirection", new EquipmentListQuery(SortDirection: value).Validate());
    }
}
