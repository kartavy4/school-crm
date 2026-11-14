using System.Data.Common;
using System.Net;
using System.Net.Http.Headers;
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
using SchoolCRM.Tests;
using Xunit;
using static SchoolCRM.IntegrationTests.AuthenticationTestClient;

namespace SchoolCRM.IntegrationTests;

public sealed class TicketAttachmentEndpointTests
{
    [PostgreSqlTheory]
    [InlineData(null,401)] [InlineData("Manager",403)] [InlineData("Teacher",200)]
    [InlineData("Teacher,Manager",200)] [InlineData("Admin",200)] [InlineData("Admin,Teacher",200)] [InlineData("Admin,Manager",200)]
    public async Task RolesOwnershipAndParentIdProtectAllThreeEndpoints(string? roles,int expected)
    {
        await using var database=await AuthenticationTestDatabase.CreateAsync(); var owner=await database.CreateUserAsync(AppRoles.Teacher);
        using var teacher=await Browser(database,owner); var ticket=await Create(teacher);
        var saved=await Uploaded(teacher,ticket.Id);
        using var client=database.Factory.CreateBrowser();
        if(roles is not null) (await LoginAsync(client,roles == "Teacher" ? owner : await database.CreateUserAsync(roles.Split(',')))).EnsureSuccessStatusCode();
        var access=roles == "Teacher" || roles?.Contains("Admin") == true;
        var status=expected == 200 && !access ? 404 : expected;
        foreach(var path in new[] { "", $"/{saved.Id}/download" })
        { using var read=await client.GetAsync($"/api/tickets/{ticket.Id}/attachments{path}"); Assert.Equal(status,(int)read.StatusCode); Assert.True(read.Headers.CacheControl?.NoStore); }
        using var post=await Upload(client,ticket.Id,TicketImageFixtures.Png()); Assert.Equal(status == 200 ? 201 : status,(int)post.StatusCode); Assert.True(post.Headers.CacheControl?.NoStore);
        if(roles?.Contains("Teacher") == true && !access)
        {
            var own=await Create(client); var ownFile=await Uploaded(client,own.Id);
            Assert.Equal(HttpStatusCode.OK,(await client.GetAsync($"/api/tickets/{own.Id}/attachments")).StatusCode);
            Assert.Equal(HttpStatusCode.OK,(await client.GetAsync($"/api/tickets/{own.Id}/attachments/{ownFile.Id}/download")).StatusCode);
        }
        var otherTicket=await Create(teacher);
        Assert.Equal(HttpStatusCode.NotFound,(await teacher.GetAsync($"/api/tickets/{otherTicket.Id}/attachments/{saved.Id}/download")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await teacher.GetAsync($"/api/attachments/{saved.Id}")).StatusCode);
    }

    [PostgreSqlTheory]
    [InlineData("disabled",401)] [InlineData("revoked",401)] [InlineData("password",403)]
    public async Task SessionGuardsCoverUploadListAndDownload(string kind,int expected)
    {
        await using var database=await AuthenticationTestDatabase.CreateAsync(); var account=await database.CreateUserAsync(AppRoles.Teacher);
        using var client=await Browser(database,account); var ticket=await Create(client); var file=await Uploaded(client,ticket.Id); var csrf=await GetCsrfAsync(client);
        await using var scope=database.Factory.Services.CreateAsyncScope(); var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user=await db.Users.SingleAsync(u=>u.Id==account.Id);
        if(kind=="disabled") user.IsActive=false; else if(kind=="revoked") user.SecurityStamp=Guid.NewGuid().ToString(); else user.MustChangePassword=true;
        await db.SaveChangesAsync();
        foreach(var path in new[] { "", $"/{file.Id}/download" }) Assert.Equal(expected,(int)(await client.GetAsync($"/api/tickets/{ticket.Id}/attachments{path}")).StatusCode);
        using var response=await Upload(client,ticket.Id,TicketImageFixtures.Png(),csrf:csrf); Assert.Equal(expected,(int)response.StatusCode);
    }

    [PostgreSqlFact]
    public async Task CsrfMultipartAllowlistAndAppendOnlyCannotBeBypassed()
    {
        await using var database=await AuthenticationTestDatabase.CreateAsync(); using var client=await Browser(database,await database.CreateUserAsync(AppRoles.Teacher));
        using var other=await Browser(database,await database.CreateUserAsync(AppRoles.Admin)); var ticket=await Create(client);
        var foreign=await GetCsrfAsync(other);
        foreach(var csrf in new TestCsrfToken?[] { null,new("invalid","X-CSRF-TOKEN"),foreign })
        { using var response=await Upload(client,ticket.Id,TicketImageFixtures.Png(),csrf:csrf,fetchCsrf:false); Assert.Equal(HttpStatusCode.BadRequest,response.StatusCode); }
        var valid=await GetCsrfAsync(client);
        using(var request=new HttpRequestMessage(HttpMethod.Post,$"/api/tickets/{ticket.Id}/attachments") { Content=JsonContent.Create(new { file="fake" }) })
        { request.Headers.Add(valid.HeaderName,valid.RequestToken); Assert.Equal(HttpStatusCode.UnsupportedMediaType,(await client.SendAsync(request)).StatusCode); }
        foreach(var extra in new[] { "UploadedById", "CreatedAt", "Id", "TicketId", "ContentType", "SizeBytes", "file" })
        { using var response=await Upload(client,ticket.Id,TicketImageFixtures.Png(),extra:extra); Assert.Equal(HttpStatusCode.BadRequest,response.StatusCode); }
        foreach(var method in new[] { HttpMethod.Put,HttpMethod.Patch,HttpMethod.Delete })
        { using var request=new HttpRequestMessage(method,$"/api/tickets/{ticket.Id}/attachments"); Assert.Equal(HttpStatusCode.MethodNotAllowed,(await client.SendAsync(request)).StatusCode); }
        Assert.Empty((await client.GetFromJsonAsync<TicketAttachmentResponse[]>($"/api/tickets/{ticket.Id}/attachments"))!);
        using var openapi=System.Text.Json.JsonDocument.Parse(await client.GetStringAsync("/api/openapi/v1.json"));
        var schema=openapi.RootElement.GetProperty("components").GetProperty("schemas").GetProperty("TicketAttachmentUploadForm");
        Assert.Equal("object",schema.GetProperty("type").GetString()); Assert.Single(schema.GetProperty("properties").EnumerateObject());
        Assert.True(schema.GetProperty("properties").TryGetProperty("file",out _));
    }

    [PostgreSqlTheory]
    [InlineData("photo.JPG","image/jpeg",true)] [InlineData("Фотография.PnG","image/png",false)]
    public async Task RoundTripMetadataSafeHeadersAndDisabledUploader(string name,string type,bool jpeg)
    {
        await using var database=await AuthenticationTestDatabase.CreateAsync(); var owner=await database.CreateUserAsync(AppRoles.Teacher);
        using var teacher=await Browser(database,owner); var ticket=await Create(teacher); var before=(await teacher.GetFromJsonAsync<TicketResponse>($"/api/tickets/{ticket.Id}"))!;
        var admin=await database.CreateUserAsync(AppRoles.Admin); using var client=await Browser(database,admin); var bytes=jpeg?TicketImageFixtures.Jpeg():TicketImageFixtures.Png(); var now=DateTime.UtcNow;
        using var response=await Upload(client,ticket.Id,bytes,name,type); Assert.Equal(HttpStatusCode.Created,response.StatusCode); Assert.Null(response.Headers.Location);
        var saved=(await response.Content.ReadFromJsonAsync<TicketAttachmentResponse>())!;
        Assert.Equal(name,saved.OriginalFileName); Assert.Equal(type,saved.ContentType); Assert.Equal(bytes.LongLength,saved.SizeBytes); Assert.Equal(admin.Id,saved.UploadedBy.Id);
        Assert.InRange(saved.CreatedAt,now.AddSeconds(-1),DateTime.UtcNow); Assert.Equal(DateTimeKind.Utc,saved.CreatedAt.Kind);
        await using var scope=database.Factory.Services.CreateAsyncScope(); var db=scope.ServiceProvider.GetRequiredService<AppDbContext>(); var uploader=await db.Users.SingleAsync(u=>u.Id==admin.Id); uploader.IsActive=false; await db.SaveChangesAsync();
        using var download=await teacher.GetAsync($"/api/tickets/{ticket.Id}/attachments/{saved.Id}/download"); Assert.Equal(HttpStatusCode.OK,download.StatusCode);
        Assert.Equal(bytes,await download.Content.ReadAsByteArrayAsync()); Assert.Equal("application/octet-stream",download.Content.Headers.ContentType?.MediaType);
        Assert.Equal("attachment",download.Content.Headers.ContentDisposition?.DispositionType); Assert.Equal(name,download.Content.Headers.ContentDisposition?.FileNameStar);
        Assert.Equal("nosniff",Assert.Single(download.Headers.GetValues("X-Content-Type-Options"))); Assert.True(download.Headers.CacheControl?.NoStore);
        var list=(await teacher.GetFromJsonAsync<TicketAttachmentResponse[]>($"/api/tickets/{ticket.Id}/attachments"))!; Assert.Equal(saved,Assert.Single(list));
        Assert.Equal(before,await teacher.GetFromJsonAsync<TicketResponse>($"/api/tickets/{ticket.Id}")); Assert.Single(await db.TicketHistoryEntries.ToListAsync());
        var stored=await db.TicketAttachments.SingleAsync(); Assert.Equal(bytes,stored.Content); Assert.Equal(stored.Content.LongLength,stored.SizeBytes);
        using var json=await teacher.GetAsync($"/api/tickets/{ticket.Id}/attachments"); var text=await json.Content.ReadAsStringAsync(); Assert.DoesNotContain("\"content\":",text); Assert.DoesNotContain("password",text,StringComparison.OrdinalIgnoreCase);
    }

    [PostgreSqlTheory]
    [InlineData("x.svg","image/svg+xml",415)] [InlineData("x.html","text/html",415)] [InlineData("x.exe","application/octet-stream",415)]
    [InlineData("x.zip","application/zip",415)] [InlineData("x.png","image/jpeg",415)] [InlineData("x.jpg","image/jpeg",415)]
    [InlineData("x.exe.png","image/png",400)] [InlineData("../x.png","image/png",400)] [InlineData("x\\y.png","image/png",400)]
    [InlineData("<b>.png","image/png",400)] [InlineData("x∕y.png","image/png",400)]
    public async Task InvalidNamesTypesOrSignatureLeaveNoRows(string name,string type,int expected)
    {
        await using var database=await AuthenticationTestDatabase.CreateAsync(); using var client=await Browser(database,await database.CreateUserAsync(AppRoles.Teacher)); var ticket=await Create(client);
        using var response=await Upload(client,ticket.Id,TicketImageFixtures.Png(),name,type); Assert.Equal(expected,(int)response.StatusCode);
        await using var scope=database.Factory.Services.CreateAsyncScope(); Assert.Empty(await scope.ServiceProvider.GetRequiredService<AppDbContext>().TicketAttachments.ToListAsync());
    }

    [PostgreSqlFact]
    public async Task EmptyFakeTruncatedAndSizeBoundariesUseActualBytes()
    {
        await using var database=await AuthenticationTestDatabase.CreateAsync(); using var client=await Browser(database,await database.CreateUserAsync(AppRoles.Teacher)); var ticket=await Create(client);
        foreach(var bytes in new[] { Array.Empty<byte>(),new byte[1],"<script/>"u8.ToArray(),TicketImageFixtures.Png()[..^1] })
        { using var response=await Upload(client,ticket.Id,bytes); Assert.Equal(bytes.Length==0?400:415,(int)response.StatusCode); }
        foreach(var size in new[] { TicketAttachment.MaxFileSize+1, (int)SchoolCRM.Api.Tickets.TicketEndpoints.AttachmentRequestLimit+1 })
        { using var response=await Upload(client,ticket.Id,new byte[size]); Assert.Equal(HttpStatusCode.RequestEntityTooLarge,response.StatusCode); }
        var exact=TicketImageFixtures.Png(TicketAttachment.MaxFileSize); using var accepted=await Upload(client,ticket.Id,exact); Assert.Equal(HttpStatusCode.Created,accepted.StatusCode);
        var file=(await accepted.Content.ReadFromJsonAsync<TicketAttachmentResponse>())!; Assert.Equal(TicketAttachment.MaxFileSize,file.SizeBytes);
        Assert.Equal(exact,await client.GetByteArrayAsync($"/api/tickets/{ticket.Id}/attachments/{file.Id}/download"));
    }

    [PostgreSqlFact]
    public async Task ParallelLimitAndDatabaseFailureAreAtomicWithoutChangingTicketOrHistory()
    {
        await using var database=await AuthenticationTestDatabase.CreateAsync(); var account=await database.CreateUserAsync(AppRoles.Teacher); using var client=await Browser(database,account); var ticket=await Create(client);
        var before=(await client.GetFromJsonAsync<TicketResponse>($"/api/tickets/{ticket.Id}"))!;
        for(var i=0;i<4;i++) await Uploaded(client,ticket.Id);
        var gate=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var attempts=Enumerable.Range(0,8).Select(async _=>
        {
            await using var context=new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(database.ConnectionString).Options);
            await gate.Task; return await new TicketAttachmentService(context).UploadAsync(ticket.Id,account.Id,false,"parallel.png","image/png",TicketImageFixtures.Png(),default);
        }).ToArray(); gate.SetResult(); var results=await Task.WhenAll(attempts);
        Assert.Single(results,r=>r.Error is null); Assert.Equal(7,results.Count(r=>r.Error==AttachmentError.Limit));
        Assert.Equal(HttpStatusCode.Conflict,(await Upload(client,ticket.Id,TicketImageFixtures.Png())).StatusCode);
        Assert.Equal(before,await client.GetFromJsonAsync<TicketResponse>($"/api/tickets/{ticket.Id}"));
        await using var scope=database.Factory.Services.CreateAsyncScope(); var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(5,await db.TicketAttachments.CountAsync()); Assert.Single(await db.TicketHistoryEntries.ToListAsync());
        var next=await Create(client);
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"TicketAttachments\" ADD CONSTRAINT \"TestAttachmentFailure\" CHECK (false) NOT VALID");
        using var failed=await Upload(client,next.Id,TicketImageFixtures.Png()); Assert.Equal(HttpStatusCode.InternalServerError,failed.StatusCode); Assert.DoesNotContain("TestAttachmentFailure",await failed.Content.ReadAsStringAsync());
        Assert.Equal(5,await db.TicketAttachments.CountAsync());
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"TicketAttachments\" DROP CONSTRAINT \"TestAttachmentFailure\"");
        await Uploaded(client,next.Id); Assert.Equal(6,await db.TicketAttachments.CountAsync());
    }

    [PostgreSqlFact]
    public async Task MalformedOrInterruptedMultipartAndHeaderInjectionNeverPersist()
    {
        await using var database=await AuthenticationTestDatabase.CreateAsync(); using var client=await Browser(database,await database.CreateUserAsync(AppRoles.Teacher)); var ticket=await Create(client);
        var csrf=await GetCsrfAsync(client);
        foreach(var name in new[] { "bad\r\nX-Evil: yes.png", "bad\0.png", "bad\n.png" })
        {
            var prefix=System.Text.Encoding.UTF8.GetBytes($"--safe-boundary\r\nContent-Disposition: form-data; name=\"file\"; filename=\"{name}\"\r\nContent-Type: image/png\r\n\r\n");
            var bytes=prefix.Concat(TicketImageFixtures.Png()).Concat("\r\n--safe-boundary--\r\n"u8.ToArray()).ToArray();
            using var request=new HttpRequestMessage(HttpMethod.Post,$"/api/tickets/{ticket.Id}/attachments") { Content=new ByteArrayContent(bytes) };
            request.Content.Headers.ContentType=MediaTypeHeaderValue.Parse("multipart/form-data; boundary=safe-boundary"); request.Headers.Add(csrf.HeaderName,csrf.RequestToken);
            using var response=await client.SendAsync(request); Assert.Equal(HttpStatusCode.BadRequest,response.StatusCode); Assert.False(response.Headers.Contains("X-Evil"));
        }
        using(var request=new HttpRequestMessage(HttpMethod.Post,$"/api/tickets/{ticket.Id}/attachments") { Content=new StringContent("--safe-boundary\r\nContent-Disposition: form-data; name=\"file\"; filename=\"x.png\"\r\nContent-Type: image/png\r\n\r\ntruncated") })
        { request.Content.Headers.ContentType=MediaTypeHeaderValue.Parse("multipart/form-data; boundary=safe-boundary"); request.Headers.Add(csrf.HeaderName,csrf.RequestToken); using var response=await client.SendAsync(request); Assert.Equal(HttpStatusCode.BadRequest,response.StatusCode); }
        Assert.Empty((await client.GetFromJsonAsync<TicketAttachmentResponse[]>($"/api/tickets/{ticket.Id}/attachments"))!);
    }

    [PostgreSqlFact]
    public async Task CancellationBeforeSaveRollsBackAndNextUploadCanSucceed()
    {
        await using var database=await AuthenticationTestDatabase.CreateAsync(); var user=await database.CreateUserAsync(AppRoles.Teacher); using var client=await Browser(database,user); var ticket=await Create(client);
        using var cancellation=new CancellationTokenSource();
        await using(var context=new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(database.ConnectionString).AddInterceptors(new CancelSave(cancellation)).Options))
            await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>new TicketAttachmentService(context).UploadAsync(ticket.Id,user.Id,false,"file.png","image/png",TicketImageFixtures.Png(),cancellation.Token));
        Assert.Empty((await client.GetFromJsonAsync<TicketAttachmentResponse[]>($"/api/tickets/{ticket.Id}/attachments"))!); await Uploaded(client,ticket.Id);
    }

    [PostgreSqlFact]
    public async Task ListUsesMetadataProjectionStableOrderingAndNoLargeContentColumn()
    {
        await using var database=await AuthenticationTestDatabase.CreateAsync(); var account=await database.CreateUserAsync(AppRoles.Teacher); using var client=await Browser(database,account); var ticket=await Create(client);
        for(var i=0;i<5;i++) await Uploaded(client,ticket.Id);
        await using var scope=database.Factory.Services.CreateAsyncScope(); var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlRawAsync("UPDATE \"TicketAttachments\" SET \"CreatedAt\" = '2026-10-27T00:00:00Z'");
        var commands=new Commands(); await using var context=new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(database.ConnectionString).AddInterceptors(commands).Options);
        var list=await new TicketAttachmentService(context).ListAsync(ticket.Id,account.Id,false,default);
        Assert.Equal(await db.TicketAttachments.OrderByDescending(a=>a.CreatedAt).ThenByDescending(a=>a.Id).Select(a=>a.Id).ToListAsync(),list!.Select(a=>a.Id));
        Assert.Equal(2,commands.Sql.Count); Assert.DoesNotContain("\"Content\"",string.Join(";",commands.Sql)); Assert.Contains("JOIN",commands.Sql[1]);
    }

    [PostgreSqlFact]
    public async Task Stage43UpgradeRepeatConstraintsAndRestrictPreserveExistingRowsAndSequence()
    {
        await using var database=await AuthenticationTestDatabase.CreateAsync(); var account=await database.CreateUserAsync(AppRoles.Teacher); using var client=await Browser(database,account); var ticket=await Create(client);
        await using var scope=database.Factory.Services.CreateAsyncScope(); var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.TicketComments.Add(TicketComment.Create(ticket.Id,account.Id,"Прежний комментарий")); await db.SaveChangesAsync();
        var migrator=db.GetService<IMigrator>(); await migrator.MigrateAsync("20261026120215_TicketCommentsAndHistory"); var before=await Snapshot(database.ConnectionString);
        var sql=migrator.GenerateScript("20261026120215_TicketCommentsAndHistory"); Assert.Contains("CREATE TABLE \"TicketAttachments\"",sql); Assert.DoesNotContain("DROP TABLE",sql); Assert.DoesNotContain("ALTER TABLE \"Tickets\"",sql); Assert.DoesNotContain("TicketNumbers",sql);
        await db.Database.MigrateAsync(); await db.Database.MigrateAsync(); Assert.False(db.Database.HasPendingModelChanges()); Assert.Equal(11, (await db.Database.GetAppliedMigrationsAsync()).Count());
        Assert.Equal(before,await Snapshot(database.ConnectionString)); Assert.Equal("IT-000002",(await Create(client)).Number);
        Assert.All(db.Model.FindEntityType(typeof(TicketAttachment))!.GetForeignKeys(),fk=>Assert.Equal(DeleteBehavior.Restrict,fk.DeleteBehavior));
        await Uploaded(client,ticket.Id);
        await using var connection=new NpgsqlConnection(database.ConnectionString); await connection.OpenAsync();
        foreach(var (name,type,size,content) in new[] {
            (" ","image/png",1L,new byte[1]), ("../x.png","image/png",1L,new byte[1]), ("x\\y.png","image/png",1L,new byte[1]),
            ("x\n.png","image/png",1L,new byte[1]), ("<b>.png","image/png",1L,new byte[1]), ("x.exe.png","image/png",1L,new byte[1]),
            ("x\u202e.png","image/png",1L,new byte[1]), ("x\u0085.png","image/png",1L,new byte[1]), ("\u00a0x.png","image/png",1L,new byte[1]), ("😀.png","image/png",1L,new byte[1]),
            ("x.svg","image/png",1L,new byte[1]), ("x.png","image/jpeg",1L,new byte[1]), ("x.png","image/png",0L,Array.Empty<byte>()),
            ("x.png","image/png",2L,new byte[1]), ("x.png","image/png",(long)TicketAttachment.MaxFileSize+1,new byte[1]) })
        {
            await using var insert=new NpgsqlCommand("INSERT INTO \"TicketAttachments\" (\"Id\",\"TicketId\",\"UploadedById\",\"OriginalFileName\",\"ContentType\",\"SizeBytes\",\"Content\",\"CreatedAt\") VALUES (@id,@ticket,@user,@name,@type,@size,@content,now())",connection);
            insert.Parameters.AddWithValue("id",Guid.NewGuid()); insert.Parameters.AddWithValue("ticket",ticket.Id); insert.Parameters.AddWithValue("user",account.Id); insert.Parameters.AddWithValue("name",name); insert.Parameters.AddWithValue("type",type); insert.Parameters.AddWithValue("size",size); insert.Parameters.AddWithValue("content",content);
            Assert.Equal(PostgresErrorCodes.CheckViolation,(await Assert.ThrowsAsync<PostgresException>(()=>insert.ExecuteNonQueryAsync())).SqlState);
        }
        foreach(var (table,id) in new[] { ("Tickets",ticket.Id),("AspNetUsers",account.Id) })
        { await using var delete=new NpgsqlCommand($"DELETE FROM \"{table}\" WHERE \"Id\"=@id",connection); delete.Parameters.AddWithValue("id",id); Assert.Equal(PostgresErrorCodes.ForeignKeyViolation,(await Assert.ThrowsAsync<PostgresException>(()=>delete.ExecuteNonQueryAsync())).SqlState); }
        await using var fks=new NpgsqlCommand("SELECT count(*)::int FROM pg_constraint WHERE conrelid='\"TicketAttachments\"'::regclass AND contype='f' AND confdeltype='r'",connection); Assert.Equal(2,await fks.ExecuteScalarAsync());
    }

    private static async Task<string> Snapshot(string connectionString)
    {
        await using var connection=new NpgsqlConnection(connectionString); await connection.OpenAsync(); var values=new List<string>();
        foreach(var table in new[] { "AspNetUsers","AspNetRoles","AspNetUserRoles","AspNetUserClaims","AspNetRoleClaims","AspNetUserLogins","AspNetUserTokens","Classrooms","Equipment","EquipmentMaintenanceRecords","Tickets","TicketComments","TicketHistoryEntries" })
        { await using var command=new NpgsqlCommand($"SELECT md5(coalesce(string_agg(row_to_json(t)::text,',' ORDER BY row_to_json(t)::text),'')) FROM \"{table}\" t",connection); values.Add((string)(await command.ExecuteScalarAsync())!); }
        await using var sequence=new NpgsqlCommand("SELECT last_value::text || ':' || is_called::text FROM \"TicketNumbers\"",connection); values.Add((string)(await sequence.ExecuteScalarAsync())!); return string.Join(";",values);
    }
    private sealed class Commands:DbCommandInterceptor
    { public List<string> Sql {get;}=[]; public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,CommandEventData data,InterceptionResult<DbDataReader> result,CancellationToken token=default) { Sql.Add(command.CommandText); return ValueTask.FromResult(result); } }
    private sealed class CancelSave(CancellationTokenSource source):SaveChangesInterceptor
    { public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data,InterceptionResult<int> result,CancellationToken token=default) { source.Cancel(); token.ThrowIfCancellationRequested(); return ValueTask.FromResult(result); } }
    private static async Task<HttpClient> Browser(AuthenticationTestDatabase db,TestAccount user) { var client=db.Factory.CreateBrowser(); (await LoginAsync(client,user)).EnsureSuccessStatusCode(); return client; }
    private static async Task<TicketCreatedResponse> Create(HttpClient client)
    { var csrf=await GetCsrfAsync(client); using var request=new HttpRequestMessage(HttpMethod.Post,"/api/tickets") { Content=JsonContent.Create(new CreateTicketRequest("Вложения","Синтетическая проверка","Other",null,null)) }; request.Headers.Add(csrf.HeaderName,csrf.RequestToken); using var response=await client.SendAsync(request); response.EnsureSuccessStatusCode(); return (await response.Content.ReadFromJsonAsync<TicketCreatedResponse>())!; }
    private static async Task<TicketAttachmentResponse> Uploaded(HttpClient client,Guid id)
    { using var response=await Upload(client,id,TicketImageFixtures.Png()); Assert.Equal(HttpStatusCode.Created,response.StatusCode); return (await response.Content.ReadFromJsonAsync<TicketAttachmentResponse>())!; }
    private static async Task<HttpResponseMessage> Upload(HttpClient client,Guid id,byte[] bytes,string name="photo.png",string type="image/png",TestCsrfToken? csrf=null,bool fetchCsrf=true,string? extra=null)
    {
        if(fetchCsrf) csrf=await GetCsrfAsync(client);
        using var form=new MultipartFormDataContent(); var file=new ByteArrayContent(bytes); file.Headers.ContentType=new MediaTypeHeaderValue(type); form.Add(file,"file",name);
        if(extra is not null) form.Add(new StringContent("spoof"),extra);
        using var request=new HttpRequestMessage(HttpMethod.Post,$"/api/tickets/{id}/attachments") { Content=form };
        if(csrf is not null) request.Headers.Add(csrf.HeaderName,csrf.RequestToken); return await client.SendAsync(request);
    }
}
