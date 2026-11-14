using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using SchoolCRM.Application.Authentication;
using SchoolCRM.Application.Tasks;
using SchoolCRM.Domain.Classrooms;
using SchoolCRM.Domain.Equipment;
using SchoolCRM.Domain.Tasks;
using SchoolCRM.Infrastructure.Persistence;
using SchoolCRM.Tests;
using Xunit;
using Ticket = SchoolCRM.Domain.Tickets.Ticket;
using TicketAttachment = SchoolCRM.Domain.Tickets.TicketAttachment;
using TicketCategory = SchoolCRM.Domain.Tickets.TicketCategory;
using TicketComment = SchoolCRM.Domain.Tickets.TicketComment;
using TicketHistoryEntry = SchoolCRM.Domain.Tickets.TicketHistoryEntry;
using Status = SchoolCRM.Domain.Tasks.TaskStatus;

namespace SchoolCRM.IntegrationTests;

// The upgrade of the assignment activity starts from the tenth migration, keeps every old table, its
// rows, the row versions and the ticket sequence and adds the two new tables without any invented
// backfill. The check is done against a real PostgreSQL, not against the model of the snapshot.
public sealed class WorkTaskActivityMigrationTests
{
    private const string AssignmentsMigration = "20261028160510_WorkTasks";
    private const string ActivityMigration = "20261114055509_TaskCommentsAndHistory";

    private static AppDbContext Context(AuthenticationTestDatabase database)
        => new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(database.ConnectionString).Options);

    [PostgreSqlFact]
    public async Task ActivityMigrationIsAdditiveRepeatableAndPreservesOldTablesRowsXminAndSequence()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var owner = await database.CreateUserAsync(AppRoles.Manager, AppRoles.Admin, AppRoles.Teacher);
        var candidate = await database.CreateUserAsync(AppRoles.Admin);
        await using var db = Context(database);
        var migrator = db.GetService<IMigrator>();

        // The fixture starts at the tenth migration: the comments and the history do not exist yet.
        await migrator.MigrateAsync(AssignmentsMigration);
        var beforeMigrations = await db.Database.GetAppliedMigrationsAsync();
        Assert.Equal(10, beforeMigrations.Count());
        Assert.Equal(AssignmentsMigration, beforeMigrations.Last());

        var room = Classroom.Create("101", "Вымышленный кабинет", 1, "Описание кабинета");
        db.Classrooms.Add(room);
        var device = Equipment.Create("Вымышленный принтер", null, null, EquipmentType.Printer, null, null,
            null, null, room.Id, null, EquipmentStatus.Active, null);
        db.Equipment.Add(device);
        db.EquipmentMaintenanceRecords.Add(EquipmentMaintenanceRecord.Create(device.Id, new DateOnly(2026, 1, 15),
            "До миграции", owner.Id));
        var ticket = Ticket.Create(42, "Прежняя заявка", "Описание заявки", TicketCategory.Other, owner.Id, room.Id,
            device.Id);
        db.Tickets.Add(ticket);
        db.TicketHistoryEntries.Add(TicketHistoryEntry.Created(ticket));
        db.TicketComments.Add(TicketComment.Create(ticket.Id, owner.Id, "Прежний комментарий"));
        db.TicketAttachments.Add(TicketAttachment.Create(ticket.Id, owner.Id, "test.png", "image/png",
            TicketImageFixtures.Png()));
        var assignment = WorkTask.Create("Прежнее поручение", "Описание поручения", owner.Id, candidate.Id,
            TaskPriority.High, new DateOnly(2026, 12, 1));
        db.WorkTasks.Add(assignment);
        await db.SaveChangesAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT setval('\"TicketNumbers\"', 42)");
        var before = await Snapshot(database.ConnectionString);

        // The new migration only adds the two tables with their checks, keys and indexes.
        var script = migrator.GenerateScript(AssignmentsMigration, ActivityMigration);
        Assert.Contains("CREATE TABLE \"TaskComments\"", script);
        Assert.Contains("CREATE TABLE \"TaskHistoryEntries\"", script);
        Assert.DoesNotContain("DROP TABLE", script);
        Assert.DoesNotContain("DROP COLUMN", script);
        Assert.DoesNotContain("ALTER TABLE", script);
        Assert.DoesNotContain("RENAME", script);
        Assert.DoesNotContain("DELETE FROM", script);
        Assert.DoesNotContain("TicketNumbers", script);

        // The migration is applied twice: the second run has nothing left to do.
        await db.Database.MigrateAsync();
        await db.Database.MigrateAsync();
        Assert.False(db.Database.HasPendingModelChanges());
        var afterMigrations = await db.Database.GetAppliedMigrationsAsync();
        Assert.Equal(11, afterMigrations.Count());
        Assert.Equal(beforeMigrations, afterMigrations.Take(10));
        Assert.Equal(ActivityMigration, afterMigrations.Last());

        // Every old row, every old field and every row version stay exactly as they were.
        Assert.Equal(before, await Snapshot(database.ConnectionString));
        // The ten old migrations are preserved row by row and the sequence keeps its state.
        Assert.Contains(before, entry => entry.StartsWith("__EFMigrationsHistory=10:", StringComparison.Ordinal));
        Assert.Contains(before, entry => entry.StartsWith("TicketNumbers=42:", StringComparison.Ordinal));

        await using var verify = Context(database);
        Assert.Equal(1, await verify.WorkTasks.AsNoTracking().CountAsync());
        Assert.Equal(0, await verify.TaskComments.AsNoTracking().CountAsync());
        Assert.Equal(0, await verify.TaskHistoryEntries.AsNoTracking().CountAsync());
        var stored = await verify.WorkTasks.AsNoTracking().SingleAsync();
        Assert.Equal(assignment.Id, stored.Id);
        Assert.Equal(owner.Id, stored.CreatedById);
        Assert.Equal(candidate.Id, stored.AssignedToId);
        Assert.Equal(TaskPriority.High, stored.Priority);
        Assert.Equal(Status.New, stored.Status);

        // The metadata of the new tables is the required one.
        var columns = await Query(database.ConnectionString,
            """
            SELECT table_name || ':' || column_name || ':' || data_type || ':' || coalesce(character_maximum_length::text, '-')
            FROM information_schema.columns
            WHERE table_name IN ('TaskComments', 'TaskHistoryEntries')
            ORDER BY 1
            """);
        Assert.Contains("TaskComments:CreatedAt:timestamp with time zone:-", columns.Select(row => row[0]));
        Assert.Contains("TaskComments:Text:character varying:4000", columns.Select(row => row[0]));
        Assert.Contains("TaskComments:TaskId:uuid:-", columns.Select(row => row[0]));
        Assert.Contains("TaskComments:AuthorId:uuid:-", columns.Select(row => row[0]));
        Assert.Contains("TaskHistoryEntries:CreatedAt:timestamp with time zone:-", columns.Select(row => row[0]));
        Assert.Contains("TaskHistoryEntries:OldDueDate:date:-", columns.Select(row => row[0]));
        Assert.Contains("TaskHistoryEntries:NewDueDate:date:-", columns.Select(row => row[0]));
        Assert.Contains("TaskHistoryEntries:EventType:character varying:24", columns.Select(row => row[0]));
        Assert.Contains("TaskHistoryEntries:OldStatus:character varying:16", columns.Select(row => row[0]));
        Assert.Contains("TaskHistoryEntries:NewStatus:character varying:16", columns.Select(row => row[0]));

        var constraints = await Query(database.ConnectionString,
            """
            SELECT c.conname || ':' || c.contype::text || ':' || rtrim(c.confdeltype::text)
            FROM pg_constraint c
            JOIN pg_class t ON t.oid = c.conrelid
            WHERE t.relname IN ('TaskComments', 'TaskHistoryEntries')
            ORDER BY 1
            """);
        Assert.Contains("CK_TaskComments_Text_NotBlank:c:", constraints.Select(row => row[0]));
        Assert.Contains("CK_TaskHistoryEntries_Values:c:", constraints.Select(row => row[0]));
        Assert.Contains("PK_TaskComments:p:", constraints.Select(row => row[0]));
        Assert.Contains("PK_TaskHistoryEntries:p:", constraints.Select(row => row[0]));
        Assert.Contains("FK_TaskComments_WorkTasks_TaskId:f:r", constraints.Select(row => row[0]));
        Assert.Contains("FK_TaskComments_AspNetUsers_AuthorId:f:r", constraints.Select(row => row[0]));
        Assert.Contains("FK_TaskHistoryEntries_WorkTasks_TaskId:f:r", constraints.Select(row => row[0]));
        Assert.Contains("FK_TaskHistoryEntries_AspNetUsers_ActorId:f:r", constraints.Select(row => row[0]));
        Assert.Contains("FK_TaskHistoryEntries_AspNetUsers_OldAssigneeId:f:r", constraints.Select(row => row[0]));
        Assert.Contains("FK_TaskHistoryEntries_AspNetUsers_NewAssigneeId:f:r", constraints.Select(row => row[0]));
        Assert.All(constraints.Where(row => row[0].Contains(":f:")), row => Assert.EndsWith(":r", row[0]));

        var indexes = await Query(database.ConnectionString,
            """
            SELECT indexname || ':' || indexdef
            FROM pg_indexes
            WHERE tablename IN ('TaskComments', 'TaskHistoryEntries')
            ORDER BY 1
            """);
        Assert.Contains(indexes, row => row[0].StartsWith("IX_TaskComments_TaskId_CreatedAt_Id:", StringComparison.Ordinal));
        Assert.Contains(indexes, row => row[0].StartsWith("IX_TaskHistoryEntries_TaskId_CreatedAt_Id:", StringComparison.Ordinal));
        Assert.Contains(indexes, row => row[0].StartsWith("IX_TaskComments_AuthorId:", StringComparison.Ordinal));
        Assert.Contains(indexes, row => row[0].StartsWith("IX_TaskHistoryEntries_ActorId:", StringComparison.Ordinal));
        Assert.Contains(indexes, row => row[0].StartsWith("IX_TaskHistoryEntries_OldAssigneeId:", StringComparison.Ordinal));
        Assert.Contains(indexes, row => row[0].StartsWith("IX_TaskHistoryEntries_NewAssigneeId:", StringComparison.Ordinal));
        Assert.Contains(indexes, row => row[0].Contains("DESC", StringComparison.Ordinal));

        // The legacy assignment keeps an empty history: the migration invents no events.
        using var browser = database.Factory.CreateBrowser();
        (await AuthenticationTestClient.LoginAsync(browser, owner)).EnsureSuccessStatusCode();
        var history = await browser.GetFromJsonAsync<TaskHistoryPage>($"/api/work-tasks/{assignment.Id}/history");
        Assert.NotNull(history); Assert.Equal(0, history!.TotalCount); Assert.Empty(history.Items);
        var comments = await browser.GetFromJsonAsync<TaskCommentPage>($"/api/work-tasks/{assignment.Id}/comments");
        Assert.NotNull(comments); Assert.Equal(0, comments!.TotalCount); Assert.Empty(comments.Items);

        // The database keeps the required checks and the restrictive keys of the new tables.
        var commenter = await database.CreateUserAsync(AppRoles.Admin);
        await using (var writing = Context(database))
        {
            writing.TaskComments.Add(TaskComment.Create(assignment.Id, commenter.Id, "Проверка ограничений",
                DateTime.UtcNow));
            await writing.SaveChangesAsync();
        }
        await using (var deleting = Context(database))
        {
            var failure = await Assert.ThrowsAsync<PostgresException>(() => deleting.Database
                .ExecuteSqlInterpolatedAsync($"DELETE FROM \"AspNetUsers\" WHERE \"Id\" = {commenter.Id}"));
            Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, failure.SqlState);
            Assert.Equal("FK_TaskComments_AspNetUsers_AuthorId", failure.ConstraintName);
        }
        await using (var blank = Context(database))
        {
            var failure = await Assert.ThrowsAsync<PostgresException>(() => blank.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO \"TaskComments\" (\"Id\", \"TaskId\", \"AuthorId\", \"Text\", \"CreatedAt\") VALUES ({Guid.NewGuid()}, {assignment.Id}, {owner.Id}, {"   "}, {DateTime.UtcNow})"));
            Assert.Equal(PostgresErrorCodes.CheckViolation, failure.SqlState);
            Assert.Equal("CK_TaskComments_Text_NotBlank", failure.ConstraintName);
        }
        await using (var event_ = Context(database))
        {
            var failure = await Assert.ThrowsAsync<PostgresException>(() => event_.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO \"TaskHistoryEntries\" (\"Id\", \"TaskId\", \"ActorId\", \"EventType\", \"OldStatus\", \"CreatedAt\") VALUES ({Guid.NewGuid()}, {assignment.Id}, {owner.Id}, {"Completed"}, {"InProgress"}, {DateTime.UtcNow})"));
            Assert.Equal(PostgresErrorCodes.CheckViolation, failure.SqlState);
            Assert.Equal("CK_TaskHistoryEntries_Values", failure.ConstraintName);
        }
    }

    // The aggregated fingerprint of every old table: all fields of every row together with its row
    // version in a stable order, the applied migrations of the old schema and the ticket sequence.
    // Only the aggregate is compared, so no row content and no credential ever reaches the output.
    private static async Task<string[]> Snapshot(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        var result = new List<string>();
        foreach (var table in new[] { "AspNetUsers", "AspNetRoles", "AspNetUserRoles", "AspNetUserClaims", "AspNetRoleClaims",
            "AspNetUserLogins", "AspNetUserTokens", "Classrooms", "Equipment", "EquipmentMaintenanceRecords", "Tickets",
            "TicketComments", "TicketHistoryEntries", "TicketAttachments", "WorkTasks" })
        {
            await using var command = new NpgsqlCommand(
                $"""
                 SELECT count(*)::text || ':' || coalesce(md5(string_agg(t."row" || ':' || t."xmin", ',' ORDER BY t."row")), 'empty')
                 FROM (SELECT to_jsonb(t)::text AS "row", xmin::text AS "xmin" FROM "{table}" t) t
                 """, connection);
            result.Add(table + "=" + (string)(await command.ExecuteScalarAsync())!);
        }
        // The ten migrations of the old schema with their fields and row versions; the new migration
        // is excluded, because it is added by the very upgrade that has to preserve the old rows.
        await using (var migrations = new NpgsqlCommand(
            """
            SELECT count(*)::text || ':' || coalesce(md5(string_agg(t."row" || ':' || t."xmin", ',' ORDER BY t."row")), 'empty')
            FROM (SELECT to_jsonb(t)::text AS "row", xmin::text AS "xmin" FROM "__EFMigrationsHistory" t
                  WHERE "MigrationId" <> '20261114055509_TaskCommentsAndHistory') t
            """, connection))
        {
            result.Add("__EFMigrationsHistory=" + (string)(await migrations.ExecuteScalarAsync())!);
        }
        await using (var sequence = new NpgsqlCommand(
            "SELECT last_value::text || ':' || is_called::text FROM \"TicketNumbers\"", connection))
        {
            result.Add("TicketNumbers=" + (string)(await sequence.ExecuteScalarAsync())!);
        }
        return result.ToArray();
    }

    private static async Task<List<string[]>> Query(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<string[]>();
        while (await reader.ReadAsync())
        {
            var row = new string[reader.FieldCount];
            for (var index = 0; index < reader.FieldCount; index++)
                row[index] = reader.IsDBNull(index) ? "" : reader.GetValue(index).ToString()!;
            rows.Add(row);
        }
        return rows;
    }
}
