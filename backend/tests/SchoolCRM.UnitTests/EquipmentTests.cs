using SchoolCRM.Application.Equipment;
using SchoolCRM.Domain.Equipment;
using Xunit;
using EquipmentEntity = SchoolCRM.Domain.Equipment.Equipment;

namespace SchoolCRM.UnitTests;

public sealed class EquipmentTests
{
    private static EquipmentRequest Input() => new(" Принтер ", " Kyocera ", " P3150dn ", "Printer", "00123", "ИНВ-01/А",
        "192.168.10.103", "00-11-22-aa-bb-cc", null, " У окна ", "Active", " Строка\n<b>Текст</b> ");
    private static EquipmentEntity Create(EquipmentRequest r) => EquipmentEntity.Create(r.Name, r.Manufacturer, r.Model,
        r.GetEquipmentType(), r.SerialNumber, r.InventoryNumber, r.IpAddress, r.MacAddress, r.ClassroomId,
        r.LocationDescription, r.GetEquipmentStatus(), r.Notes);
    private static void Update(EquipmentEntity e, EquipmentRequest r) => e.Update(r.Name, r.Manufacturer, r.Model,
        r.GetEquipmentType(), r.SerialNumber, r.InventoryNumber, r.IpAddress, r.MacAddress, r.ClassroomId,
        r.LocationDescription, r.GetEquipmentStatus(), r.Notes);

    [Fact]
    public void ValidEquipmentTrimsNormalizesAndPreservesStringNumbers()
    {
        var e = Create(Input());
        Assert.NotEqual(Guid.Empty, e.Id);
        Assert.Equal("Принтер", e.Name);
        Assert.Equal("Kyocera", e.Manufacturer);
        Assert.Equal("P3150dn", e.Model);
        Assert.Equal("00123", e.SerialNumber);
        Assert.Equal("ИНВ-01/А", e.InventoryNumber);
        Assert.Equal("У окна", e.LocationDescription);
        Assert.Equal("Строка\n<b>Текст</b>", e.Notes);
        Assert.Equal("00:11:22:AA:BB:CC", e.MacAddress);
        Assert.Equal(DateTimeKind.Utc, e.CreatedAt.Kind);
        Assert.Null(e.UpdatedAt);
    }

    [Theory]
    [InlineData(null)] [InlineData("")] [InlineData("  ")] [InlineData("bad\0")] [InlineData("bad\n")]
    public void NameIsRequiredAndRejectsControls(string? value)
    {
        var r = Input() with { Name = value };
        Assert.Contains("Name", r.Validate());
        Assert.Throws<ArgumentException>(() => Create(r));
    }

    [Fact]
    public void EveryStringLimitIsEnforcedAfterTrim()
    {
        var max = Input() with { Name = " " + new string('x', 200) + " ", Manufacturer = new string('x', 120),
            Model = new string('x', 200), SerialNumber = new string('0', 100), InventoryNumber = new string('x', 100),
            LocationDescription = new string('x', 200), Notes = new string('x', 2000) };
        Assert.Empty(max.Validate());
        foreach (var r in new[] { max with { Name = new string('x', 201) }, max with { Manufacturer = new string('x', 121) },
            max with { Model = new string('x', 201) }, max with { SerialNumber = new string('x', 101) },
            max with { InventoryNumber = new string('x', 101) }, max with { LocationDescription = new string('x', 201) },
            max with { Notes = new string('x', 2001) }, max with { IpAddress = new string('x', 46) }, max with { MacAddress = new string('x', 18) } })
            Assert.NotEmpty(r.Validate());
        Assert.Contains("Notes", (max with { Notes = "bad\0" }).Validate());
        Assert.Contains("Notes", (max with { Notes = "bad\u0001" }).Validate());
        Assert.Empty((max with { Notes = "plain\r\n\ttext" }).Validate());
    }

    [Theory]
    [InlineData(null)] [InlineData("")] [InlineData("  ")]
    public void OptionalFieldsAndAddressesCanBeMissing(string? value)
    {
        var e = Create(Input() with { Manufacturer = value, Model = value, SerialNumber = value, InventoryNumber = value,
            IpAddress = value, MacAddress = value, LocationDescription = value, Notes = value, Type = "Switch" });
        Assert.Null(e.Manufacturer); Assert.Null(e.Model); Assert.Null(e.SerialNumber); Assert.Null(e.InventoryNumber);
        Assert.Null(e.IpAddress); Assert.Null(e.MacAddress); Assert.Null(e.ClassroomId); Assert.Null(e.LocationDescription); Assert.Null(e.Notes);
    }

    [Theory]
    [InlineData("Unknown")] [InlineData("printer")] [InlineData("0")] [InlineData("Printer, Switch")] [InlineData(null)]
    public void ApiEnumsRejectUnknownMissingNumericOrNoncanonicalNames(string? value)
    {
        Assert.Contains("Type", (Input() with { Type = value }).Validate());
        Assert.Contains("Status", (Input() with { Status = value }).Validate());
    }

    [Fact]
    public void DomainRejectsUnknownEnumsAndEmptyClassroom()
    {
        Assert.Throws<ArgumentException>(() => EquipmentEntity.Create("a", null, null, (EquipmentType)999, null, null, null, null, null, null, EquipmentStatus.Active, null));
        Assert.Throws<ArgumentException>(() => EquipmentEntity.Create("a", null, null, EquipmentType.Printer, null, null, null, null, null, null, (EquipmentStatus)999, null));
        Assert.Contains("ClassroomId", (Input() with { ClassroomId = Guid.Empty }).Validate());
        foreach (var type in Enum.GetNames<EquipmentType>()) Assert.Empty((Input() with { Type = type }).Validate());
        foreach (var status in Enum.GetNames<EquipmentStatus>()) Assert.Empty((Input() with { Status = status }).Validate());
    }

    [Theory]
    [InlineData("192.168.10.103", "192.168.10.103")] [InlineData("10.0.0.15", "10.0.0.15")]
    [InlineData("2001:0db8:0:0:0:0:0:1", "2001:db8::1")] [InlineData("::1", "::1")]
    public void IpAcceptsIpv4AndIpv6(string input, string normalized) => Assert.Equal(normalized, Create(Input() with { IpAddress = input }).IpAddress);

    [Theory]
    [InlineData("not-ip")] [InlineData("999.0.0.1")] [InlineData("127.1")] [InlineData("0x7f000001")]
    [InlineData("010.0.0.1")] [InlineData("192.168.1.1:80")] [InlineData("fe80::1%1")] [InlineData("[::1]")]
    public void InvalidIpRejected(string ip) => Assert.Contains("IpAddress", (Input() with { IpAddress = ip }).Validate());

    [Theory]
    [InlineData("00:11:22:AA:BB:CC")] [InlineData("00-11-22-aa-bb-cc")]
    public void MacAcceptsBothStandardFormats(string mac) => Assert.Equal("00:11:22:AA:BB:CC", Create(Input() with { MacAddress = mac }).MacAddress);

    [Theory]
    [InlineData("001122AABBCC")] [InlineData("00:11-22:AA:BB:CC")] [InlineData("00:11:22:AA:BB:GG")] [InlineData("00:11:22")]
    public void InvalidMacRejected(string mac) => Assert.Contains("MacAddress", (Input() with { MacAddress = mac }).Validate());

    [Fact]
    public void UpdatesAreAtomicAndNormalizedNoOpPreservesTimestamp()
    {
        var r = Input(); var e = Create(r);
        Update(e, r with { MacAddress = "00:11:22:AA:BB:CC" });
        Assert.Null(e.UpdatedAt);
        Assert.Throws<ArgumentException>(() => Update(e, r with { Name = "Other", Status = "Unknown" }));
        Assert.Equal("Принтер", e.Name); Assert.Equal(EquipmentStatus.Active, e.Status); Assert.Null(e.UpdatedAt);
        Update(e, r with { Status = "Repair" });
        Assert.Equal(EquipmentStatus.Repair, e.Status); Assert.Equal(DateTimeKind.Utc, e.UpdatedAt!.Value.Kind);
        var updated = e.UpdatedAt; Update(e, r with { Status = "Repair" }); Assert.Equal(updated, e.UpdatedAt);
        Update(e, r with { Status = "Retired" }); Assert.Equal(EquipmentStatus.Retired, e.Status);
    }

    [Theory]
    [InlineData(0, 20, false)] [InlineData(-1, 20, false)] [InlineData(1000001, 20, false)]
    [InlineData(1, 0, false)] [InlineData(1, 101, false)] [InlineData(1, 1, true)] [InlineData(1000000, 100, true)]
    public void PaginationIsBounded(int page, int size, bool valid) => Assert.Equal(valid, new EquipmentListQuery(page, size).Validate().Count == 0);
}
