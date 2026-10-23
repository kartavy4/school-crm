using SchoolCRM.Application.Equipment;
using SchoolCRM.Domain.Equipment;
using Xunit;

namespace SchoolCRM.UnitTests;

public sealed class MaintenanceRecordTests
{
    [Fact]
    public void CreateTrimsTextKeepsCalendarDateAndSetsServerIdentityAndUtcTime()
    {
        var equipment = Guid.NewGuid(); var author = Guid.NewGuid();
        var before = DateTime.UtcNow;
        var record = EquipmentMaintenanceRecord.Create(equipment, new DateOnly(1990, 2, 1), "  Замена\r\nRoller\tOK  ", author);
        Assert.NotEqual(Guid.Empty, record.Id); Assert.Equal(equipment, record.EquipmentId);
        Assert.Equal(author, record.CreatedByUserId); Assert.Equal(new DateOnly(1990, 2, 1), record.PerformedOn);
        Assert.Equal("Замена\r\nRoller\tOK", record.Description); Assert.Equal(DateTimeKind.Utc, record.CreatedAt.Kind);
        Assert.InRange(record.CreatedAt, before, DateTime.UtcNow);
        Assert.NotEqual(record.Id, EquipmentMaintenanceRecord.Create(equipment, record.PerformedOn, "Работы", author).Id);
    }

    [Theory]
    [InlineData(null)] [InlineData("")] [InlineData(" \t\r\n ")] [InlineData("bad\0")]
    [InlineData("bad\u0001")] [InlineData("bad\u007f")] [InlineData("bad\u0085")]
    public void RejectsEmptyOrControlDescriptions(string? description)
    {
        Assert.Contains("Description", EquipmentMaintenanceRecord.Validate(Guid.NewGuid(), new(2026, 10, 22), description, Guid.NewGuid()));
        Assert.Throws<ArgumentException>(() => EquipmentMaintenanceRecord.Create(Guid.NewGuid(), new(2026, 10, 22), description, Guid.NewGuid()));
    }

    [Fact]
    public void EnforcesTrimmedLengthAndAllowsPlainHtmlText()
    {
        Assert.Equal(2000, EquipmentMaintenanceRecord.Create(Guid.NewGuid(), new(2026, 10, 22), " " + new string('я', 2000) + " ", Guid.NewGuid()).Description.Length);
        Assert.Contains("Description", EquipmentMaintenanceRecord.Validate(Guid.NewGuid(), new(2026, 10, 22), new string('x', 2001), Guid.NewGuid()));
        Assert.Equal("<script>text</script>", EquipmentMaintenanceRecord.Create(Guid.NewGuid(), new(2026, 10, 22), "<script>text</script>", Guid.NewGuid()).Description);
    }

    [Fact]
    public void RequiresEquipmentAuthorAndDateAndRequestCannotSetServerFields()
    {
        var errors = EquipmentMaintenanceRecord.Validate(Guid.Empty, default, "Работы", Guid.Empty);
        Assert.Equal(3, errors.Count);
        foreach (var field in new[] { "EquipmentId", "CreatedByUserId", "PerformedOn" }) Assert.Contains(field, errors);
        Assert.Contains("PerformedOn", new CreateMaintenanceRecordRequest(null, "Работы").Validate(Guid.NewGuid(), Guid.NewGuid()));
        Assert.Equal(new[] { "Description", "PerformedOn" }, typeof(CreateMaintenanceRecordRequest).GetProperties().Select(p => p.Name).Order().ToArray());
        Assert.All(typeof(EquipmentMaintenanceRecord).GetProperties().Where(p => !p.GetMethod!.IsStatic), p => Assert.False(p.SetMethod?.IsPublic));
    }

    [Theory]
    [InlineData(0, 20, "Page")] [InlineData(1000001, 20, "Page")]
    [InlineData(1, 0, "PageSize")] [InlineData(1, 101, "PageSize")]
    public void RejectsInvalidPagination(int page, int size, string field)
        => Assert.Contains(field, new MaintenanceRecordListQuery(page, size).Validate());

    [Fact]
    public void PaginationDefaultsAndMaximumAreValid()
    {
        var query = new MaintenanceRecordListQuery();
        Assert.Equal(1, query.Page); Assert.Equal(20, query.PageSize); Assert.Empty(query.Validate());
        Assert.Empty(new MaintenanceRecordListQuery(1000000, 100).Validate());
    }
}
