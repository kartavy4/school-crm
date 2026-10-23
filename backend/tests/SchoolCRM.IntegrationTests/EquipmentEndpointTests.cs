using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SchoolCRM.Application.Authentication;
using SchoolCRM.Application.Classrooms;
using SchoolCRM.Application.Equipment;
using SchoolCRM.Infrastructure.Equipment;
using SchoolCRM.Infrastructure.Identity;
using SchoolCRM.Infrastructure.Persistence;
using Xunit;
using static SchoolCRM.IntegrationTests.AuthenticationTestClient;

namespace SchoolCRM.IntegrationTests;

public sealed class EquipmentEndpointTests
{
    private static EquipmentRequest Input(Guid? classroom = null) => new(" Принтер ", " Kyocera ", " P3150dn ", "Printer",
        "00123", "ИНВ-01", "192.168.10.103", "00-11-22-aa-bb-cc", classroom, " У окна ", "Active", " <b>Текст</b>\nСтрока ");

    [PostgreSqlTheory]
    [InlineData(null, 401, 401)] [InlineData("Teacher", 200, 403)] [InlineData("Manager", 200, 403)]
    [InlineData("Teacher,Manager", 200, 403)] [InlineData("Admin", 200, 201)] [InlineData("Admin,Teacher", 200, 201)]
    public async Task AccessMatrixEnforcesAllFiveEndpoints(string? roles, int read, int write)
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        using var admin = await AdminAsync(database);
        var existing = await CreateAsync(admin);
        using var client = database.Factory.CreateBrowser();
        if (roles is not null) (await LoginAsync(client, await database.CreateUserAsync(roles.Split(',')))).EnsureSuccessStatusCode();
        foreach (var path in new[] { "/api/equipment", "/api/equipment?search=Kyocera&type=Printer&sortBy=name&sortDirection=desc", $"/api/equipment/{existing.Id}" })
        {
            using var response = await client.GetAsync(path);
            Assert.Equal(read, (int)response.StatusCode); Assert.True(response.Headers.CacheControl?.NoStore);
        }
        using var post = await SendAsync(client, HttpMethod.Post, "/api/equipment", Input());
        Assert.Equal(write, (int)post.StatusCode);
        using var put = await SendAsync(client, HttpMethod.Put, $"/api/equipment/{existing.Id}", Input() with { Status = "Repair" });
        Assert.Equal(write == 201 ? 200 : write, (int)put.StatusCode);
        using var delete = await SendAsync(client, HttpMethod.Delete, $"/api/equipment/{existing.Id}");
        Assert.Equal(write == 201 ? 204 : write, (int)delete.StatusCode);
        Assert.True(delete.Headers.CacheControl?.NoStore);
        Assert.Equal(write == 201 ? HttpStatusCode.NotFound : HttpStatusCode.OK, (await admin.GetAsync($"/api/equipment/{existing.Id}")).StatusCode);
    }

    [PostgreSqlFact]
    public async Task CrudPersistsEveryFieldLinksClassroomsAndPreventsMassAssignment()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        using var client = await AdminAsync(database);
        var firstRoom = await ClassroomAsync(client, "207"); var secondRoom = await ClassroomAsync(client, "208");
        var e = await CreateAsync(client, Input(firstRoom.Id));
        Assert.Equal("Принтер", e.Name); Assert.Equal("Kyocera", e.Manufacturer); Assert.Equal("P3150dn", e.Model);
        Assert.Equal("00123", e.SerialNumber); Assert.Equal("ИНВ-01", e.InventoryNumber);
        Assert.Equal("00:11:22:AA:BB:CC", e.MacAddress); Assert.Equal("192.168.10.103", e.IpAddress);
        Assert.Equal("У окна", e.LocationDescription); Assert.Equal("<b>Текст</b>\nСтрока", e.Notes);
        Assert.Equal(firstRoom.Id, e.ClassroomId); Assert.Equal(firstRoom.Number, e.ClassroomNumber); Assert.Equal(firstRoom.Name, e.ClassroomName);
        Assert.Equal("Printer", e.Type); Assert.Equal("Active", e.Status); Assert.Null(e.UpdatedAt);
        Assert.Equal(DateTimeKind.Utc, e.CreatedAt.Kind);
        Assert.Equal(e, await client.GetFromJsonAsync<EquipmentResponse>($"/api/equipment/{e.Id}"));
        // Same IP/serial/inventory numbers are permitted; uniqueness is not a business rule.
        await CreateAsync(client);
        using var update = await SendAsync(client, HttpMethod.Put, $"/api/equipment/{e.Id}", new
        {
            Name = " Switch ", Type = "Switch", Status = "Repair", ClassroomId = secondRoom.Id, IpAddress = "2001:0db8::1",
            Id = Guid.NewGuid(), CreatedAt = DateTime.UnixEpoch, UpdatedAt = DateTime.UnixEpoch, ClassroomNumber = "fake"
        });
        update.EnsureSuccessStatusCode(); var changed = (await update.Content.ReadFromJsonAsync<EquipmentResponse>())!;
        Assert.Equal(e.Id, changed.Id); Assert.Equal(e.CreatedAt, changed.CreatedAt); Assert.NotNull(changed.UpdatedAt);
        Assert.Equal("Switch", changed.Type); Assert.Equal("Repair", changed.Status); Assert.Equal("2001:db8::1", changed.IpAddress);
        Assert.Equal(secondRoom.Id, changed.ClassroomId); Assert.Equal(secondRoom.Number, changed.ClassroomNumber);
        Assert.Null(changed.Manufacturer); Assert.Null(changed.Notes);
        var unlinked = new EquipmentRequest("Switch", null, null, "Switch", null, null, null, null, null, null, "Retired", null);
        using var unlink = await SendAsync(client, HttpMethod.Put, $"/api/equipment/{e.Id}", unlinked);
        var retired = (await unlink.Content.ReadFromJsonAsync<EquipmentResponse>())!;
        Assert.Null(retired.ClassroomId); Assert.Null(retired.ClassroomNumber); Assert.Null(retired.ClassroomName); Assert.Equal("Retired", retired.Status);
        using var noop = await SendAsync(client, HttpMethod.Put, $"/api/equipment/{e.Id}", unlinked);
        Assert.Equal(retired.UpdatedAt, (await noop.Content.ReadFromJsonAsync<EquipmentResponse>())!.UpdatedAt);
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(client, HttpMethod.Delete, $"/api/equipment/{e.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/equipment/{e.Id}")).StatusCode);
        Assert.Equal(2, (await client.GetFromJsonAsync<ClassroomPage>("/api/classrooms"))!.TotalCount);
    }

    [PostgreSqlFact]
    public async Task PaginationIsServerSideAndStableWhenTimestampsTie()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        using var client = await AdminAsync(database);
        for (var i = 0; i < 5; i++) await CreateAsync(client, Input() with { Name = $"Device {i}" });
        await using var scope = database.Factory.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE \"Equipment\" SET \"CreatedAt\" = {DateTime.UnixEpoch}");
        var ordered = await db.Equipment.AsNoTracking().OrderBy(e => e.CreatedAt).ThenBy(e => e.Id).Select(e => e.Id).ToListAsync();
        var ids = new List<Guid>();
        for (var page = 1; page <= 3; page++)
        {
            var result = (await client.GetFromJsonAsync<EquipmentPage>($"/api/equipment?page={page}&pageSize=2"))!;
            Assert.Equal(5, result.TotalCount); Assert.Equal(page, result.Page); Assert.Equal(2, result.PageSize);
            ids.AddRange(result.Items.Select(e => e.Id));
        }
        Assert.Equal(ordered, ids);
        Assert.Equal(ordered[0], (await client.GetFromJsonAsync<EquipmentPage>("/api/equipment?pageSize=2"))!.Items[0].Id);
        Assert.Empty((await client.GetFromJsonAsync<EquipmentPage>("/api/equipment?page=1000000&pageSize=100"))!.Items);
    }

    [PostgreSqlFact]
    public async Task ValidationRejectsInvalidEnumsAddressesIdsPayloadsAndMissingClassrooms()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); using var client = await AdminAsync(database);
        foreach (var query in new[] { "page=0", "page=1000001", "pageSize=0", "pageSize=101", "page=abc" })
            Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/equipment?" + query)).StatusCode);
        var e = await CreateAsync(client);
        foreach (var r in new[] { Input() with { Name = null }, Input() with { Name = " " }, Input() with { Name = new string('x', 201) },
            Input() with { Type = "0" }, Input() with { Type = "Unknown" }, Input() with { Type = null }, Input() with { Status = null },
            Input() with { Status = "Online" }, Input() with { IpAddress = "invalid" }, Input() with { MacAddress = "invalid" },
            Input() with { Notes = "bad\0" }, Input(Guid.Empty), Input(Guid.NewGuid()) })
        {
            foreach (var (method, path) in new[] { (HttpMethod.Post, "/api/equipment"), (HttpMethod.Put, $"/api/equipment/{e.Id}") })
            {
                using var response = await SendAsync(client, method, path, r);
                Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
                Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
                if (r.ClassroomId is not null) Assert.Contains("ClassroomId", await response.Content.ReadAsStringAsync());
            }
        }
        Assert.Equal(e, await client.GetFromJsonAsync<EquipmentResponse>($"/api/equipment/{e.Id}"));
        foreach (var id in new[] { "invalid", Guid.Empty.ToString() })
            foreach (var method in new[] { HttpMethod.Get, HttpMethod.Put, HttpMethod.Delete })
                Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(client, method, "/api/equipment/" + id, method == HttpMethod.Put ? Input() : null)).StatusCode);
        foreach (var method in new[] { HttpMethod.Get, HttpMethod.Put, HttpMethod.Delete })
            Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(client, method, "/api/equipment/" + Guid.NewGuid(), method == HttpMethod.Put ? Input() : null)).StatusCode);
        var csrf = await GetCsrfAsync(client);
        foreach (var payload in new[] { "{", "{\"name\":\"a\",\"type\":0,\"status\":\"Active\"}", "{\"name\":\"a\",\"type\":\"Printer\",\"classroomId\":\"bad\"}" })
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/equipment") { Content = new StringContent(payload, Encoding.UTF8, "application/json") };
            request.Headers.Add(csrf.HeaderName, csrf.RequestToken);
            Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(request)).StatusCode);
        }
    }

    [PostgreSqlFact]
    public async Task CsrfIdentityBindingAndRequiredPasswordChangeProtectAllMutations()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); using var admin = await AdminAsync(database);
        var e = await CreateAsync(admin); using var anonymousClient = database.Factory.CreateBrowser(); var anonymous = await GetCsrfAsync(anonymousClient);
        using var other = await AdminAsync(database); var foreign = await GetCsrfAsync(other);
        foreach (var csrf in new TestCsrfToken?[] { null, new("invalid", "X-CSRF-TOKEN"), foreign, anonymous })
            foreach (var method in new[] { HttpMethod.Post, HttpMethod.Put, HttpMethod.Delete })
            {
                using var response = await SendAsync(admin, method, method == HttpMethod.Post ? "/api/equipment" : $"/api/equipment/{e.Id}",
                    method == HttpMethod.Delete ? null : Input(), csrf, freshCsrf: false);
                Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            }
        var me = (await admin.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me"))!;
        await using (var scope = database.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>(); var user = await db.Users.SingleAsync(u => u.Id == me.Id);
            user.MustChangePassword = true; await db.SaveChangesAsync();
        }
        foreach (var method in new[] { HttpMethod.Get, HttpMethod.Post, HttpMethod.Put, HttpMethod.Delete })
        {
            using var response = await SendAsync(admin, method, (method == HttpMethod.Get || method == HttpMethod.Post) ? "/api/equipment?search=Kyocera" : $"/api/equipment/{e.Id}",
                method == HttpMethod.Put || method == HttpMethod.Post ? Input() : null);
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode); Assert.Contains("password_change_required", await response.Content.ReadAsStringAsync());
        }
        (await LogoutAsync(admin)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await admin.GetAsync("/api/equipment")).StatusCode);
    }

    [PostgreSqlTheory]
    [InlineData(false)] [InlineData(true)]
    public async Task DisabledAndRevokedSessionsCannotAccessEquipment(bool disabled)
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); var account = await database.CreateUserAsync(AppRoles.Admin);
        using var client = database.Factory.CreateBrowser(); (await LoginAsync(client, account)).EnsureSuccessStatusCode();
        var csrf = await GetCsrfAsync(client);
        await using (var scope = database.Factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(); var user = (await users.FindByIdAsync(account.Id.ToString()))!;
            if (disabled) { user.IsActive = false; Assert.True((await users.UpdateAsync(user)).Succeeded); }
            else Assert.True((await users.UpdateSecurityStampAsync(user)).Succeeded);
        }
        foreach (var method in new[] { HttpMethod.Get, HttpMethod.Post, HttpMethod.Put, HttpMethod.Delete })
            Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(client, method, method == HttpMethod.Put || method == HttpMethod.Delete
                ? "/api/equipment/" + Guid.NewGuid() : "/api/equipment?search=Kyocera", method == HttpMethod.Put || method == HttpMethod.Post ? Input() : null, csrf, false)).StatusCode);
    }

    [PostgreSqlFact]
    public async Task MigrationPreservesClassroomsAndAllIdentityTablesAndEnforcesConstraints()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); using var client = await AdminAsync(database);
        var classroom = await ClassroomAsync(client, "207");
        await using var scope = database.Factory.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.GetService<IMigrator>().MigrateAsync("20261022080154_Classrooms");
        var before = await SnapshotAsync(database.ConnectionString);
        await db.Database.MigrateAsync(); await db.Database.MigrateAsync();
        Assert.True(before.SequenceEqual(await SnapshotAsync(database.ConnectionString)), "Stage 3.1 data must be preserved.");
        Assert.False(db.Database.HasPendingModelChanges());
        var e = await CreateAsync(client, Input(classroom.Id));
        foreach (var (field, value) in new[] { ("Type", "Unknown"), ("Status", "Online"), ("Name", " ") })
        {
            var sql = field switch
            {
                "Type" => "UPDATE \"Equipment\" SET \"Type\" = {0} WHERE \"Id\" = {1}",
                "Status" => "UPDATE \"Equipment\" SET \"Status\" = {0} WHERE \"Id\" = {1}",
                _ => "UPDATE \"Equipment\" SET \"Name\" = {0} WHERE \"Id\" = {1}"
            };
            var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(sql, value, e.Id));
            Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
        }
        var fk = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync($"UPDATE \"Equipment\" SET \"ClassroomId\" = {Guid.NewGuid()} WHERE \"Id\" = {e.Id}"));
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, fk.SqlState);
        var restrict = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM \"Classrooms\" WHERE \"Id\" = {classroom.Id}"));
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, restrict.SqlState);
        Assert.Equal(e, await client.GetFromJsonAsync<EquipmentResponse>($"/api/equipment/{e.Id}"));
        using var connection = new NpgsqlConnection(database.ConnectionString); await connection.OpenAsync();
        using var command = new NpgsqlCommand("SELECT \"Type\" || ':' || \"Status\" FROM \"Equipment\" LIMIT 1", connection);
        Assert.Equal("Printer:Active", await command.ExecuteScalarAsync());
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(client, HttpMethod.Delete, $"/api/equipment/{e.Id}")).StatusCode);
        Assert.True(before.SequenceEqual(await SnapshotAsync(database.ConnectionString)));
    }

    [PostgreSqlFact]
    public async Task ClassroomDisappearingAfterValidationProducesFieldErrorAndNoPartialWrite()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); using var client = await AdminAsync(database);
        var room = await ClassroomAsync(client, "207");
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(database.ConnectionString)
            .AddInterceptors(new DeleteClassroomBeforeSave(room.Id)).Options;
        await using var db = new AppDbContext(options);
        var result = await new EquipmentService(db).CreateAsync(Input(room.Id), CancellationToken.None);
        Assert.Equal(EquipmentOperationError.Validation, result.Error); Assert.Contains("ClassroomId", result.Errors!);
        Assert.Equal(0, await db.Equipment.CountAsync());
    }

    [PostgreSqlFact]
    public async Task DeleteWithReferencesIsConflictAndUnrelatedDatabaseErrorsAreSafe500()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); using var client = await AdminAsync(database);
        var e = await CreateAsync(client);
        await using var scope = database.Factory.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE \"TestEquipmentReferences\" (\"EquipmentId\" uuid NOT NULL REFERENCES \"Equipment\"(\"Id\") ON DELETE RESTRICT)");
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO \"TestEquipmentReferences\" VALUES ({e.Id})");
        using var delete = await SendAsync(client, HttpMethod.Delete, $"/api/equipment/{e.Id}");
        Assert.Equal(HttpStatusCode.Conflict, delete.StatusCode);
        Assert.DoesNotContain("TestEquipmentReferences", await delete.Content.ReadAsStringAsync());
        Assert.Equal(e, await client.GetFromJsonAsync<EquipmentResponse>($"/api/equipment/{e.Id}"));
        await db.Database.ExecuteSqlRawAsync("CREATE UNIQUE INDEX \"TestEquipmentNameUnique\" ON \"Equipment\" (\"Name\")");
        using var unrelated = await SendAsync(client, HttpMethod.Post, "/api/equipment", Input());
        Assert.Equal(HttpStatusCode.InternalServerError, unrelated.StatusCode);
        Assert.DoesNotContain("TestEquipmentNameUnique", await unrelated.Content.ReadAsStringAsync());
    }

    [PostgreSqlFact]
    public async Task ProductionHttpsEnforcementIncludesEquipmentAndPreservesNoStore()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        await using var factory = new AuthenticationTestFactory(database.ConnectionString, "Production");
        using var http = factory.CreateBrowser(); http.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");
        using var rejected = await http.GetAsync("/api/equipment?search=Kyocera");
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode); Assert.True(rejected.Headers.CacheControl?.NoStore);
        using var https = factory.CreateBrowser(https: true);
        Assert.Equal(HttpStatusCode.Unauthorized, (await https.GetAsync("/api/equipment")).StatusCode);
    }

    private sealed class DeleteClassroomBeforeSave(Guid id) : SaveChangesInterceptor
    {
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            await eventData.Context!.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM \"Classrooms\" WHERE \"Id\" = {id}", cancellationToken);
            return result;
        }
    }
    private static async Task<List<string>> SnapshotAsync(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString); await connection.OpenAsync(); var values = new List<string>();
        foreach (var table in new[] { "AspNetUsers", "AspNetRoles", "AspNetUserRoles", "AspNetUserClaims", "AspNetRoleClaims", "AspNetUserLogins", "AspNetUserTokens", "Classrooms" })
        {
            await using var command = new NpgsqlCommand($"SELECT coalesce(jsonb_agg(to_jsonb(t) ORDER BY to_jsonb(t)::text)::text, '[]') FROM \"{table}\" t", connection);
            values.Add((string)(await command.ExecuteScalarAsync())!);
        }
        return values;
    }
    private static async Task<HttpClient> AdminAsync(AuthenticationTestDatabase database)
    {
        var client = database.Factory.CreateBrowser(); (await LoginAsync(client, await database.CreateUserAsync(AppRoles.Admin))).EnsureSuccessStatusCode(); return client;
    }
    private static async Task<ClassroomResponse> ClassroomAsync(HttpClient client, string number)
    {
        using var response = await SendAsync(client, HttpMethod.Post, "/api/classrooms", new CreateClassroomRequest(number, "Тестовый кабинет", null, null));
        response.EnsureSuccessStatusCode(); return (await response.Content.ReadFromJsonAsync<ClassroomResponse>())!;
    }
    private static async Task<EquipmentResponse> CreateAsync(HttpClient client, EquipmentRequest? input = null)
    {
        using var response = await SendAsync(client, HttpMethod.Post, "/api/equipment", input ?? Input());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode); Assert.True(response.Headers.CacheControl?.NoStore);
        var value = (await response.Content.ReadFromJsonAsync<EquipmentResponse>())!;
        Assert.Equal($"/api/equipment/{value.Id}", response.Headers.Location?.ToString()); return value;
    }
    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path,
        object? body = null, TestCsrfToken? csrf = null, bool freshCsrf = true)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null) request.Content = JsonContent.Create(body);
        if (method != HttpMethod.Get && freshCsrf) csrf ??= await GetCsrfAsync(client);
        if (csrf is not null) request.Headers.Add(csrf.HeaderName, csrf.RequestToken);
        return await client.SendAsync(request);
    }
}
