using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SchoolCRM.Application.Authentication;
using SchoolCRM.Application.Equipment;
using SchoolCRM.Domain.Classrooms;
using SchoolCRM.Domain.Equipment;
using SchoolCRM.Infrastructure.Persistence;
using Xunit;
using static SchoolCRM.IntegrationTests.AuthenticationTestClient;
using EquipmentEntity = SchoolCRM.Domain.Equipment.Equipment;

namespace SchoolCRM.IntegrationTests;

public sealed class EquipmentSearchTests
{
    [PostgreSqlFact]
    public async Task SearchUsesAllSixFieldsWithCasePartialCyrillicNullsAndLiteralWildcards()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        using var client = await ReaderAsync(database);
        await using var scope = database.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var device = Device("ПрИнТеР УчИтЕлЯ", manufacturer: "Kyocera", model: "P3150dn", serial: "001234-S", inventory: "000567-И", ip: "192.0.2.103");
        var special = new[] { Device("percent%literal"), Device("under_score"), Device(@"back\slash"), Device("quote' OR 1=1 --") };
        db.Equipment.AddRange(special.Append(device).Append(Device("Switch без адресов")));
        await db.SaveChangesAsync();
        foreach (var search in new[] { "принтер", "УЧИТЕЛЯ", "  kYoCeRa  ", "p3150", "192.0.2.103", "0.2.", "001234", "000567-И" })
        {
            var page = await ListAsync(client, "search=" + Uri.EscapeDataString(search));
            Assert.Equal(device.Id, Assert.Single(page.Items).Id); Assert.Equal(1, page.TotalCount);
            Assert.Equal(device.IpAddress, page.Items[0].IpAddress); Assert.Equal(device.SerialNumber, page.Items[0].SerialNumber);
        }
        foreach (var (search, expected) in new[] { ("%", special[0]), ("_", special[1]), ("\\", special[2]), ("' OR 1=1 --", special[3]) })
            Assert.Equal(expected.Id, Assert.Single((await ListAsync(client, "search=" + Uri.EscapeDataString(search))).Items).Id);
        foreach (var search in new[] { "", "   " }) Assert.Equal(6, (await ListAsync(client, "search=" + Uri.EscapeDataString(search))).TotalCount);
        Assert.Empty((await ListAsync(client, "search=missing")).Items);
        Assert.Empty((await ListAsync(client, "search=" + new string('x', 200))).Items);
        using var response = await client.GetAsync("/api/equipment?search=Kyocera");
        Assert.True(response.Headers.CacheControl?.NoStore);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(new[] { "classroomId", "classroomName", "classroomNumber", "id", "inventoryNumber", "ipAddress", "manufacturer", "model", "name", "serialNumber", "status", "type" },
            json.RootElement.GetProperty("items")[0].EnumerateObject().Select(p => p.Name).Order().ToArray());
    }

    [PostgreSqlFact]
    public async Task FiltersCombineWithSearchAndFilteredCountPagesAndUnknownClassroom()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); using var client = await ReaderAsync(database);
        await using var scope = database.Factory.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var room = Classroom.Create("207", null, null, null); var other = Classroom.Create("0101", null, null, null);
        db.Classrooms.AddRange(room, other);
        var a = Device("A", room.Id, manufacturer: "Kyocera"); var b = Device("B", other.Id, manufacturer: "Kyocera");
        var c = Device("C", room.Id, status: EquipmentStatus.Repair, manufacturer: "Kyocera");
        var d = Device("D", room.Id, EquipmentType.Switch); var e = Device("E", type: EquipmentType.Computer, status: EquipmentStatus.Reserve);
        var f = Device("F", type: EquipmentType.Scanner, status: EquipmentStatus.Retired);
        db.Equipment.AddRange(a, b, c, d, e, f); await db.SaveChangesAsync();
        var cases = new (string Query, EquipmentEntity[] Expected)[] {
            ("type=Printer", [a,b,c]), ("status=Active", [a,b,d]), ($"classroomId={room.Id}", [a,c,d]),
            ("withoutClassroom=true", [e,f]), ("withoutClassroom=false", [a,b,c,d,e,f]),
            ("type=Printer&status=Active", [a,b]), ($"type=Printer&classroomId={room.Id}", [a,c]),
            ("search=Kyocera&type=Printer", [a,b,c]),
            ($"search=Kyocera&type=Printer&status=Active&classroomId={room.Id}", [a]),
            ("status=Reserve&withoutClassroom=true", [e]), ($"classroomId={Guid.NewGuid()}", []) };
        foreach (var (query, expected) in cases)
        {
            var result = await ListAsync(client, query);
            Assert.Equal(expected.Length, result.TotalCount);
            Assert.Equal(expected.Select(x => x.Id).Order(), result.Items.Select(x => x.Id).Order());
        }
        var ids = new List<Guid>();
        for (var page = 1; page <= 3; page++)
        {
            var result = await ListAsync(client, $"search=Kyocera&type=Printer&sortBy=name&sortDirection=desc&pageSize=1&page={page}");
            Assert.Equal(3, result.TotalCount); Assert.Equal(page, result.Page); Assert.Equal(1, result.PageSize);
            ids.Add(Assert.Single(result.Items).Id);
        }
        Assert.Equal(new[] { c.Id, b.Id, a.Id }, ids);
        Assert.Empty((await ListAsync(client, "type=Printer&page=4&pageSize=1")).Items);
        Assert.Equal(2, (await ListAsync(client, "type=Printer&pageSize=2")).Items.Count);
        Assert.Equal(6, (await ListAsync(client, "page=1&pageSize=20")).TotalCount);
    }

    [PostgreSqlFact]
    public async Task EverySortRunsBeforePaginationWithNullsLastAndIdAscendingForTies()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); using var client = await ReaderAsync(database);
        await using var scope = database.Factory.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var first = Classroom.Create("0101", null, null, null); var second = Classroom.Create("101А", null, null, null);
        db.Classrooms.AddRange(first, second);
        var a = Device("A", first.Id, EquipmentType.Computer, EquipmentStatus.Active, "A", "A", inventory: "001");
        var b = Device("B", second.Id, EquipmentType.Switch, EquipmentStatus.Retired, "B", "B", inventory: "002");
        var c = Device("B", second.Id, EquipmentType.Switch, EquipmentStatus.Retired, "B", "B", inventory: "002");
        var n = Device("Z", type: EquipmentType.Printer, status: EquipmentStatus.Repair);
        db.Equipment.AddRange(a,b,c,n); await db.SaveChangesAsync();
        await db.Equipment.ExecuteUpdateAsync(set => set.SetProperty(e => e.CreatedAt, DateTime.UnixEpoch));
        var tied = new[] { b.Id, c.Id }.Order().ToArray();
        var lower = new[] { a.Id }.Concat(tied).ToArray();
        var higher = tied.Append(a.Id).ToArray();
        foreach (var field in new[] { "name", "manufacturer", "model", "inventoryNumber", "classroomNumber" })
            foreach (var direction in new[] { "asc", "desc" })
            {
                var expected = field == "name" && direction == "desc" ? new[] { n.Id }.Concat(higher).ToArray()
                    : (direction == "asc" ? lower : higher).Append(n.Id).ToArray();
                await AssertPagesAsync(client, field, direction, expected);
            }
        foreach (var field in new[] { "type", "status" })
        {
            await AssertPagesAsync(client, field, "asc", new[] { a.Id, n.Id }.Concat(tied).ToArray());
            await AssertPagesAsync(client, field, "desc", tied.Concat([n.Id, a.Id]).ToArray());
        }
        var allIds = new[] { a.Id, b.Id, c.Id, n.Id }.Order().ToArray();
        foreach (var direction in new[] { "asc", "desc" }) await AssertPagesAsync(client, "createdAt", direction, allIds);
        Assert.Equal(allIds, (await ListAsync(client, "page=1&pageSize=20")).Items.Select(x => x.Id));
        await db.Equipment.Where(x => x.Id == n.Id).ExecuteUpdateAsync(set => set.SetProperty(x => x.CreatedAt, DateTime.UnixEpoch.AddDays(1)));
        await AssertPagesAsync(client, "createdAt", "asc", allIds.Where(id => id != n.Id).Append(n.Id).ToArray());
        await AssertPagesAsync(client, "createdAt", "desc", new[] { n.Id }.Concat(allIds.Where(id => id != n.Id)).ToArray());
    }

    [PostgreSqlFact]
    public async Task InvalidSearchFiltersAndSortAreValidationProblems()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); using var client = await ReaderAsync(database);
        foreach (var query in new[] { "type=Unknown", "type=0", "type=printer", "type=", "status=Broken", "status=1", "status=",
            "classroomId=invalid", "classroomId=", $"classroomId={Guid.Empty}", "withoutClassroom=yes", "withoutClassroom=1", "withoutClassroom=",
            $"classroomId={Guid.NewGuid()}&withoutClassroom=true", "sortBy=passwordHash", "sortBy=Name", "sortBy=", "sortDirection=random", "sortDirection=ASC",
            "search=" + new string('x',201), "search=bad%00", "search=bad%0A" })
        {
            using var response = await client.GetAsync("/api/equipment?" + query);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode); Assert.True(response.Headers.CacheControl?.NoStore);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.True(json.RootElement.GetProperty("errors").EnumerateObject().Any());
        }
    }

    private static async Task AssertPagesAsync(HttpClient client, string field, string direction, Guid[] expected)
    {
        var ids = new List<Guid>();
        for (var page = 1; page <= 4; page++)
            ids.Add(Assert.Single((await ListAsync(client, $"sortBy={field}&sortDirection={direction}&pageSize=1&page={page}")).Items).Id);
        Assert.Equal(expected, ids); Assert.Equal(expected.Length, ids.Distinct().Count());
    }
    private static EquipmentEntity Device(string name, Guid? room = null, EquipmentType type = EquipmentType.Printer,
        EquipmentStatus status = EquipmentStatus.Active, string? manufacturer = null, string? model = null,
        string? serial = null, string? inventory = null, string? ip = null)
        => EquipmentEntity.Create(name, manufacturer, model, type, serial, inventory, ip, null, room, null, status, null);
    private static async Task<HttpClient> ReaderAsync(AuthenticationTestDatabase database)
    {
        var client = database.Factory.CreateBrowser(); (await LoginAsync(client, await database.CreateUserAsync(AppRoles.Teacher))).EnsureSuccessStatusCode(); return client;
    }
    private static async Task<EquipmentPage> ListAsync(HttpClient client, string query)
        => (await client.GetFromJsonAsync<EquipmentPage>("/api/equipment?" + query))!;
}
