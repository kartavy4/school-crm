using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SchoolCRM.Application.Authentication;
using SchoolCRM.Application.Tickets;
using SchoolCRM.Domain.Tickets;
using SchoolCRM.Infrastructure.Persistence;
using SchoolCRM.Infrastructure.Tickets;
using Xunit;
using static SchoolCRM.IntegrationTests.AuthenticationTestClient;

namespace SchoolCRM.IntegrationTests;

public sealed class TicketActivityEndpointTests
{
    [PostgreSqlTheory]
    [InlineData(null,401)] [InlineData("Manager",403)] [InlineData("Teacher",200)]
    [InlineData("Teacher,Manager",200)] [InlineData("Admin",200)] [InlineData("Admin,Teacher",200)] [InlineData("Admin,Manager",200)]
    public async Task EveryActivityEndpointEnforcesRolesOwnershipAndNoStore(string? roles, int expected)
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var owner = await database.CreateUserAsync(AppRoles.Teacher); using var teacher = await Browser(database,owner);
        var ticket = await Create(teacher); using var client = database.Factory.CreateBrowser();
        if (roles is not null)
        {
            var account = roles == "Teacher" ? owner : await database.CreateUserAsync(roles.Split(','));
            (await LoginAsync(client,account)).EnsureSuccessStatusCode();
        }
        var accessible = roles == "Teacher" || roles?.Contains("Admin") == true;
        var resourceStatus = expected == 200 && !accessible ? 404 : expected;
        foreach (var kind in new[] { "comments", "history" })
        {
            using var read = await client.GetAsync($"/api/tickets/{ticket.Id}/{kind}");
            Assert.Equal(resourceStatus,(int)read.StatusCode); Assert.True(read.Headers.CacheControl?.NoStore);
        }
        using var post = await Comment(client,ticket.Id,new { Text = "Сообщение" });
        Assert.Equal(resourceStatus == 200 ? 201 : resourceStatus,(int)post.StatusCode); Assert.True(post.Headers.CacheControl?.NoStore);
        if (roles?.Contains("Teacher") == true && !accessible)
        {
            var own = await Create(client);
            Assert.Equal(HttpStatusCode.Created,(await Comment(client,own.Id,new { Text = "Своё" })).StatusCode);
            Assert.Equal(HttpStatusCode.OK,(await client.GetAsync($"/api/tickets/{own.Id}/history")).StatusCode);
        }
        using var foreign = await Browser(database,await database.CreateUserAsync(AppRoles.Teacher));
        Assert.Equal(HttpStatusCode.NotFound,(await foreign.GetAsync($"/api/tickets/{ticket.Id}/comments")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await Comment(foreign,ticket.Id,new { Text = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await foreign.GetAsync($"/api/tickets/{ticket.Id}/history")).StatusCode);
    }

    [PostgreSqlFact]
    public async Task CsrfValidationAndAppendOnlyRoutesCannotBeBypassed()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); var owner = await database.CreateUserAsync(AppRoles.Teacher);
        using var client = await Browser(database,owner); using var other = await Browser(database,await database.CreateUserAsync(AppRoles.Admin));
        var ticket = await Create(client); var foreignToken = await GetCsrfAsync(other);
        foreach (var token in new TestCsrfToken?[] { null,new("invalid","X-CSRF-TOKEN"),foreignToken })
        {
            using var request = new HttpRequestMessage(HttpMethod.Post,$"/api/tickets/{ticket.Id}/comments") { Content = JsonContent.Create(new { Text = "test" }) };
            if (token is not null) request.Headers.Add(token.HeaderName,token.RequestToken);
            Assert.Equal(HttpStatusCode.BadRequest,(await client.SendAsync(request)).StatusCode);
        }
        Assert.Equal(HttpStatusCode.Created,(await Comment(client,ticket.Id,new { Text = "valid" })).StatusCode);
        foreach (var kind in new[] { "comments", "history" })
        foreach (var method in new[] { HttpMethod.Put,HttpMethod.Patch,HttpMethod.Delete })
        { using var request = new HttpRequestMessage(method,$"/api/tickets/{ticket.Id}/{kind}") { Content = JsonContent.Create(new { Text = "spoof" }) }; Assert.Equal(HttpStatusCode.MethodNotAllowed,(await client.SendAsync(request)).StatusCode); }
        Assert.Equal(HttpStatusCode.MethodNotAllowed,(await client.PostAsJsonAsync($"/api/tickets/{ticket.Id}/history",new { EventType = "Created" })).StatusCode);
    }

    [PostgreSqlTheory]
    [InlineData("disabled",401)] [InlineData("revoked",401)] [InlineData("password",403)]
    public async Task ExistingSessionGuardsCoverActivity(string kind,int expected)
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); var account = await database.CreateUserAsync(AppRoles.Teacher);
        using var client = await Browser(database,account); var ticket = await Create(client); var csrf = await GetCsrfAsync(client);
        await using var scope = database.Factory.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.SingleAsync(u => u.Id == account.Id);
        if (kind == "disabled") user.IsActive = false; else if (kind == "revoked") user.SecurityStamp = Guid.NewGuid().ToString(); else user.MustChangePassword = true;
        await db.SaveChangesAsync();
        foreach (var path in new[] { "comments", "history" }) Assert.Equal(expected,(int)(await client.GetAsync($"/api/tickets/{ticket.Id}/{path}")).StatusCode);
        using var request = new HttpRequestMessage(HttpMethod.Post,$"/api/tickets/{ticket.Id}/comments") { Content = JsonContent.Create(new { Text = "text" }) }; request.Headers.Add(csrf.HeaderName,csrf.RequestToken);
        Assert.Equal(expected,(int)(await client.SendAsync(request)).StatusCode);
    }

    [PostgreSqlFact]
    public async Task CommentsValidateAllowlistParallelAppendAndNeverTouchClosedTicketVersion()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); var account = await database.CreateUserAsync(AppRoles.Admin,AppRoles.Teacher);
        using var client = await Browser(database,account); var ticket = await Create(client); var before = await Detail(client,ticket.Id);
        using var closed = await Put(client,ticket.Id,"status",new { Status = "Closed",before.Version }); closed.EnsureSuccessStatusCode(); before = await Detail(client,ticket.Id);
        foreach (var text in new[] { "", "  ", new string('x',4001), "bad\0text", "bad\u0001" }) Assert.Equal(HttpStatusCode.BadRequest,(await Comment(client,ticket.Id,new { Text = text })).StatusCode);
        var now = DateTime.UtcNow;
        using var posted = await Comment(client,ticket.Id,new { Text = "  <script>text</script>\r\n\tКириллица  ", AuthorId = Guid.NewGuid(), CreatedAt = "2000-01-01T00:00:00Z", TicketId = Guid.NewGuid(), Id = Guid.Empty });
        Assert.Equal(HttpStatusCode.Created,posted.StatusCode); Assert.Null(posted.Headers.Location);
        var saved = (await posted.Content.ReadFromJsonAsync<TicketCommentResponse>())!;
        Assert.Equal(account.Id,saved.Author.Id); Assert.Equal("<script>text</script>\r\n\tКириллица",saved.Text); Assert.InRange(saved.CreatedAt,now.AddSeconds(-1),DateTime.UtcNow); Assert.Equal(DateTimeKind.Utc,saved.CreatedAt.Kind);
        using var second = await Browser(database,account);
        var responses = await Task.WhenAll(Comment(client,ticket.Id,new { Text = "parallel-a" }), Comment(second,ticket.Id,new { Text = "parallel-b" }));
        Assert.All(responses,r => { Assert.Equal(HttpStatusCode.Created,r.StatusCode); r.Dispose(); });
        Assert.Equal(before,await Detail(client,ticket.Id));
        var page = (await client.GetFromJsonAsync<TicketCommentPage>($"/api/tickets/{ticket.Id}/comments"))!;
        Assert.Equal(3,page.TotalCount); Assert.Equal(3,page.Items.Select(c => c.Id).Distinct().Count()); Assert.Contains(page.Items,c => c == saved);
        Assert.Equal(2,(await client.GetFromJsonAsync<TicketHistoryPage>($"/api/tickets/{ticket.Id}/history"))!.TotalCount);
    }

    [PostgreSqlFact]
    public async Task ActivityPaginationIsBoundedStableAndUsesJoinsWithoutNPlusOne()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); var account = await database.CreateUserAsync(AppRoles.Teacher); using var client = await Browser(database,account); var ticket = await Create(client);
        await using var scope = database.Factory.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.TicketComments.AddRange(Enumerable.Range(0,25).Select(i => TicketComment.Create(ticket.Id,account.Id,"Comment " + i)));
        await db.SaveChangesAsync(); await db.Database.ExecuteSqlRawAsync("UPDATE \"TicketComments\" SET \"CreatedAt\" = '2026-10-26T00:00:00Z'");
        foreach (var kind in new[] { "comments","history" })
        foreach (var query in new[] { "page=0","page=1000001","pageSize=0","pageSize=101","page=abc" }) Assert.Equal(HttpStatusCode.BadRequest,(await client.GetAsync($"/api/tickets/{ticket.Id}/{kind}?{query}")).StatusCode);
        var ids = new List<Guid>();
        for (var page = 1; page <= 3; page++) { var part = (await client.GetFromJsonAsync<TicketCommentPage>($"/api/tickets/{ticket.Id}/comments?page={page}&pageSize=10"))!; Assert.Equal(25,part.TotalCount); ids.AddRange(part.Items.Select(c => c.Id)); }
        Assert.Equal(await db.TicketComments.OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id).Select(c => c.Id).ToListAsync(),ids);
        var commands = new Commands(); await using var instrumented = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(database.ConnectionString).AddInterceptors(commands).Options);
        var service = new TicketService(instrumented);
        foreach (var size in new[] { 1,100 })
        {
            commands.Sql.Clear(); await service.CommentsAsync(ticket.Id,account.Id,false,new(PageSize:size),default); Assert.Equal(3,commands.Sql.Count);
            Assert.Contains("LIMIT",commands.Sql[2]); Assert.Contains("JOIN",commands.Sql[2]); Assert.DoesNotContain("PasswordHash",commands.Sql[2]);
            commands.Sql.Clear(); await service.HistoryAsync(ticket.Id,account.Id,false,new(PageSize:size),default); Assert.Equal(3,commands.Sql.Count); Assert.Contains("LEFT JOIN",commands.Sql[2]);
        }
    }

    [PostgreSqlFact]
    public async Task HistoryTracksActualActorTypedChangesNoopsClosureReopenAndCurrentDisabledNames()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); var teacher = await database.CreateUserAsync(AppRoles.Teacher); using var owner = await Browser(database,teacher); var ticket = await Create(owner);
        var admin = await database.CreateUserAsync(AppRoles.Admin); using var client = await Browser(database,admin); var candidate = await database.CreateUserAsync(AppRoles.Admin);
        var current = await Detail(client,ticket.Id);
        foreach (var (kind,body) in new (string,object)[] { ("status",new { Status="InProgress",current.Version,ActorId=teacher.Id }) })
            (await Put(client,ticket.Id,kind,body)).EnsureSuccessStatusCode();
        current = await Detail(client,ticket.Id); (await Put(client,ticket.Id,"priority",new { Priority="High",current.Version })).EnsureSuccessStatusCode();
        current = await Detail(client,ticket.Id); (await Put(client,ticket.Id,"assignee",new { AssignedToId=candidate.Id,current.Version })).EnsureSuccessStatusCode();
        current = await Detail(client,ticket.Id); (await Put(client,ticket.Id,"assignee",new { AssignedToId=admin.Id,current.Version })).EnsureSuccessStatusCode();
        current = await Detail(client,ticket.Id); (await Put(client,ticket.Id,"assignee",new { AssignedToId=(Guid?)null,current.Version })).EnsureSuccessStatusCode();
        foreach (var status in new[] { "Resolved","Closed","Waiting" }) { current = await Detail(client,ticket.Id); (await Put(client,ticket.Id,"status",new { Status=status,current.Version })).EnsureSuccessStatusCode(); }
        current = await Detail(client,ticket.Id);
        foreach (var kind in new[] { "status","priority","assignee" })
        { object body = kind == "status" ? new { current.Status,current.Version } : kind == "priority" ? new { current.Priority,current.Version } : new { AssignedToId=(Guid?)null,current.Version }; (await Put(client,ticket.Id,kind,body)).EnsureSuccessStatusCode(); }
        Assert.Equal(current,await Detail(client,ticket.Id));
        Assert.Equal(HttpStatusCode.Conflict,(await Put(client,ticket.Id,"priority",new { Priority="Low",Version=1 })).StatusCode);
        await using var scope = database.Factory.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>(); var user = await db.Users.SingleAsync(u => u.Id == candidate.Id); user.DisplayName="Отключённый исполнитель"; user.IsActive=false; await db.SaveChangesAsync();
        var history = (await owner.GetFromJsonAsync<TicketHistoryPage>($"/api/tickets/{ticket.Id}/history"))!; Assert.Equal(9,history.TotalCount);
        var created = Assert.Single(history.Items,h => h.EventType == "Created"); Assert.Equal(teacher.Id,created.Actor.Id);
        Assert.All(history.Items.Where(h => h != created),h => Assert.Equal(admin.Id,h.Actor.Id));
        Assert.Single(history.Items,h => h.EventType == "Closed");
        Assert.Contains(history.Items,h => h.EventType == "StatusChanged" && h.OldStatus == "Closed" && h.NewStatus == "Waiting");
        Assert.Contains(history.Items,h => h.OldPriority == "Normal" && h.NewPriority == "High");
        Assert.Contains(history.Items,h => h.NewAssignee?.Id == candidate.Id && h.NewAssignee.DisplayName == "Отключённый исполнитель");
        var expected = await db.TicketHistoryEntries.OrderByDescending(h => h.CreatedAt).ThenByDescending(h => h.Id).Select(h => h.Id).ToListAsync();
        var paged = new List<Guid>(); for(var page=1;page<=5;page++) paged.AddRange((await client.GetFromJsonAsync<TicketHistoryPage>($"/api/tickets/{ticket.Id}/history?page={page}&pageSize=2"))!.Items.Select(h=>h.Id)); Assert.Equal(expected,paged);
    }

    [PostgreSqlFact]
    public async Task ConcurrentUpdatesHaveExactlyOneHistoryAndHistoryFailureRollsBackTicketAndCreation()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); var admin = await database.CreateUserAsync(AppRoles.Admin,AppRoles.Teacher); using var client = await Browser(database,admin); var ticket = await Create(client); var current = await Detail(client,ticket.Id);
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously); var entered=0;
        var barrier = new BeforeSave(async () => { if(Interlocked.Increment(ref entered)==2) gate.TrySetResult(); await gate.Task.WaitAsync(TimeSpan.FromSeconds(10)); });
        await using var a = Context(database,barrier); await using var b = Context(database,barrier);
        var results = await Task.WhenAll(new TicketService(a).ChangeStatusAsync(ticket.Id,admin.Id,new("Waiting",current.Version),default),new TicketService(b).ChangePriorityAsync(ticket.Id,admin.Id,new("Critical",current.Version),default));
        Assert.Single(results,r=>r.Error is null); Assert.Single(results,r=>r.Error == TicketOperationError.Conflict);
        await using var scope = database.Factory.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var recorded = await db.TicketHistoryEntries.Where(h=>h.TicketId==ticket.Id).ToListAsync(); Assert.Equal(2,recorded.Count);
        current = await Detail(client,ticket.Id); var changed=Assert.Single(recorded,h=>h.EventType!=TicketHistoryEventType.Created);
        Assert.True(changed.EventType == TicketHistoryEventType.StatusChanged ? current.Status == "Waiting" && current.Priority == "Normal" : current.Priority == "Critical" && current.Status == "New");
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"TicketHistoryEntries\" ADD CONSTRAINT \"TestHistoryFailure\" CHECK (\"EventType\" NOT IN ('PriorityChanged','Created')) NOT VALID");
        using var failed = await Put(client,ticket.Id,"priority",new { Priority="Low",current.Version }); Assert.Equal(HttpStatusCode.InternalServerError,failed.StatusCode); Assert.DoesNotContain("TestHistoryFailure",await failed.Content.ReadAsStringAsync());
        Assert.Equal(current,await Detail(client,ticket.Id)); Assert.Equal(2,await db.TicketHistoryEntries.CountAsync());
        using var failedCreate = await Send(client,HttpMethod.Post,"/api/tickets",new CreateTicketRequest("Fail","Fail","Other",null,null)); Assert.Equal(HttpStatusCode.InternalServerError,failedCreate.StatusCode);
        Assert.Equal(1,await db.Tickets.CountAsync()); Assert.Equal(2,await db.TicketHistoryEntries.CountAsync());
    }

    [PostgreSqlFact]
    public async Task Stage42UpgradePreservesAllDataSequenceKeysAndOldTicketHasNoSyntheticHistory()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync(); var admin=await database.CreateUserAsync(AppRoles.Admin,AppRoles.Teacher); using var client=await Browser(database,admin); var ticket=await Create(client);
        await using var scope=database.Factory.Services.CreateAsyncScope(); var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.GetService<IMigrator>().MigrateAsync("20261026071737_TicketProcessing");
        var keys=Directory.GetFiles(database.KeysPath).ToDictionary(p=>Path.GetFileName(p)!,p=>File.ReadAllText(p));
        var before=await Snapshot(database.ConnectionString);
        await db.Database.MigrateAsync(); await db.Database.MigrateAsync();
        Assert.Equal(before,await Snapshot(database.ConnectionString)); Assert.False(db.Database.HasPendingModelChanges()); Assert.Equal(11, (await db.Database.GetAppliedMigrationsAsync()).Count());
        Assert.Equal(keys,Directory.GetFiles(database.KeysPath).ToDictionary(p=>Path.GetFileName(p)!,p=>File.ReadAllText(p)));
        Assert.Empty((await client.GetFromJsonAsync<TicketHistoryPage>($"/api/tickets/{ticket.Id}/history"))!.Items); Assert.Equal(ticket.Number,(await Detail(client,ticket.Id)).Number);
        var current=await Detail(client,ticket.Id); (await Put(client,ticket.Id,"status",new { Status="Waiting",current.Version })).EnsureSuccessStatusCode(); Assert.NotEqual(current.Version,(await Detail(client,ticket.Id)).Version);
        Assert.Equal("IT-000002",(await Create(client)).Number);
        var comments=db.Model.FindEntityType(typeof(TicketComment))!; var history=db.Model.FindEntityType(typeof(TicketHistoryEntry))!;
        Assert.All(comments.GetForeignKeys().Concat(history.GetForeignKeys()),fk=>Assert.Equal(DeleteBehavior.Restrict,fk.DeleteBehavior));
        await using var connection=new NpgsqlConnection(database.ConnectionString); await connection.OpenAsync();
        await using var indices=new NpgsqlCommand("SELECT count(*)::int FROM pg_indexes WHERE indexname IN ('IX_TicketComments_TicketId_CreatedAt_Id','IX_TicketHistoryEntries_TicketId_CreatedAt_Id')",connection); Assert.Equal(2,await indices.ExecuteScalarAsync());
        await using var fks=new NpgsqlCommand("SELECT count(*)::int FROM pg_constraint WHERE conrelid IN ('\"TicketComments\"'::regclass,'\"TicketHistoryEntries\"'::regclass) AND contype='f' AND confdeltype='r'",connection); Assert.Equal(6,await fks.ExecuteScalarAsync());
        await using var deletion=new NpgsqlCommand("DELETE FROM \"Tickets\" WHERE \"Id\"=@id",connection); deletion.Parameters.AddWithValue("id",ticket.Id); Assert.Equal(PostgresErrorCodes.ForeignKeyViolation,(await Assert.ThrowsAsync<PostgresException>(()=>deletion.ExecuteNonQueryAsync())).SqlState);
        await using var invalid=new NpgsqlCommand("INSERT INTO \"TicketHistoryEntries\" (\"Id\",\"TicketId\",\"ActorId\",\"EventType\",\"CreatedAt\") VALUES (@id,@ticket,@actor,'Unknown',now())",connection); invalid.Parameters.AddWithValue("id",Guid.NewGuid()); invalid.Parameters.AddWithValue("ticket",ticket.Id); invalid.Parameters.AddWithValue("actor",admin.Id); Assert.Equal(PostgresErrorCodes.CheckViolation,(await Assert.ThrowsAsync<PostgresException>(()=>invalid.ExecuteNonQueryAsync())).SqlState);
    }

    private static async Task<string> Snapshot(string connectionString)
    {
        await using var connection=new NpgsqlConnection(connectionString); await connection.OpenAsync();
        // Fixed table allowlist, aggregate fingerprints only; never expose fixture identities or credentials.
        var values=new List<string>();
        foreach(var table in new[] { "AspNetUsers","AspNetRoles","AspNetUserRoles","AspNetUserClaims","AspNetRoleClaims","AspNetUserLogins","AspNetUserTokens","Classrooms","Equipment","EquipmentMaintenanceRecords","Tickets" })
        {
            var sql=$"SELECT md5(coalesce(string_agg(row_to_json(t)::text,',' ORDER BY row_to_json(t)::text),'')) FROM \"{table}\" t";
            await using var command=new NpgsqlCommand(sql,connection); values.Add((string)(await command.ExecuteScalarAsync())!);
        }
        await using var sequence=new NpgsqlCommand("SELECT last_value::text || ':' || is_called::text FROM \"TicketNumbers\"",connection); values.Add((string)(await sequence.ExecuteScalarAsync())!); return string.Join(";",values);
    }
    private static AppDbContext Context(AuthenticationTestDatabase db,IInterceptor interceptor)=>new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(db.ConnectionString).AddInterceptors(interceptor).Options);
    private sealed class BeforeSave(Func<Task> action):SaveChangesInterceptor
    { public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData e,InterceptionResult<int> result,CancellationToken token=default) { await action(); return result; } }
    private sealed class Commands:DbCommandInterceptor
    { public List<string> Sql {get;}=[]; public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,CommandEventData data,InterceptionResult<DbDataReader> result,CancellationToken token=default) { Sql.Add(command.CommandText); return ValueTask.FromResult(result); } }
    private static async Task<HttpClient> Browser(AuthenticationTestDatabase db,TestAccount account) { var client=db.Factory.CreateBrowser(); (await LoginAsync(client,account)).EnsureSuccessStatusCode(); return client; }
    private static async Task<TicketCreatedResponse> Create(HttpClient client) { using var response=await Send(client,HttpMethod.Post,"/api/tickets",new CreateTicketRequest("Тест","Описание","Other",null,null)); response.EnsureSuccessStatusCode(); return (await response.Content.ReadFromJsonAsync<TicketCreatedResponse>())!; }
    private static Task<TicketResponse> Detail(HttpClient client,Guid id)=>client.GetFromJsonAsync<TicketResponse>($"/api/tickets/{id}")!;
    private static Task<HttpResponseMessage> Comment(HttpClient client,Guid id,object body)=>Send(client,HttpMethod.Post,$"/api/tickets/{id}/comments",body);
    private static Task<HttpResponseMessage> Put(HttpClient client,Guid id,string kind,object body)=>Send(client,HttpMethod.Put,$"/api/tickets/{id}/{kind}",body);
    private static async Task<HttpResponseMessage> Send(HttpClient client,HttpMethod method,string url,object body)
    { var csrf=await GetCsrfAsync(client); using var request=new HttpRequestMessage(method,url) { Content=JsonContent.Create(body) }; request.Headers.Add(csrf.HeaderName,csrf.RequestToken); return await client.SendAsync(request); }
}
