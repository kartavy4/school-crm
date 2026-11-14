using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;
using SchoolCRM.Application.Authentication;
using SchoolCRM.Domain.Tasks;
using SchoolCRM.Infrastructure.Persistence;
using Xunit;

namespace SchoolCRM.IntegrationTests;

// The typed history of an assignment is protected by a database check constraint. A direct SQL insert
// must not be able to store an event without the values of its own type: a PostgreSQL check only
// rejects FALSE, so a missing value has to be rejected explicitly and not by an UNKNOWN comparison.
public sealed class TaskHistoryConstraintTests
{
    [PostgreSqlFact]
    public async Task DirectSqlCannotStoreAnEventWithoutTheValuesOfItsType()
    {
        await using var database = await AuthenticationTestDatabase.CreateAsync();
        var manager = await database.CreateUserAsync(AppRoles.Manager);
        var admin = await database.CreateUserAsync(AppRoles.Admin);
        var next = await database.CreateUserAsync(AppRoles.Admin);
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(database.ConnectionString).Options);
        var task = WorkTask.Create("Вымышленное поручение", "Описание", manager.Id, admin.Id, TaskPriority.Normal,
            new DateOnly(2026, 12, 1));
        db.WorkTasks.Add(task); await db.SaveChangesAsync();

        // A valid event of every type is accepted by the database.
        foreach (var shape in new[]
        {
            new Shape("Created"),
            new Shape("StatusChanged", OldStatus: "New", NewStatus: "InProgress"),
            new Shape("Completed", OldStatus: "InProgress", NewStatus: "Completed"),
            new Shape("Cancelled", OldStatus: "Blocked", NewStatus: "Cancelled"),
            new Shape("PriorityChanged", OldPriority: "Low", NewPriority: "High"),
            new Shape("DueDateChanged", OldDueDate: new DateOnly(2026, 12, 1), NewDueDate: new DateOnly(2026, 12, 9)),
            new Shape("AssigneeChanged", OldAssigneeId: admin.Id, NewAssigneeId: next.Id),
        })
            Assert.Null(await Insert(db, task.Id, manager.Id, shape));

        // A missing or wrong value of the own type is rejected, including the completion and the
        // cancellation without a new status.
        foreach (var shape in new[]
        {
            new Shape("Completed", OldStatus: "InProgress"),
            new Shape("Cancelled", OldStatus: "New"),
            new Shape("Completed", NewStatus: "Completed"),
            new Shape("StatusChanged", OldStatus: "New"),
            new Shape("StatusChanged", OldStatus: "New", NewStatus: "New"),
            new Shape("StatusChanged", OldStatus: "New", NewStatus: "Unknown"),
            new Shape("Created", OldStatus: "New"),
            new Shape("PriorityChanged", OldPriority: "Normal", NewPriority: "Unknown"),
            new Shape("PriorityChanged", OldPriority: "Normal"),
            new Shape("DueDateChanged", OldDueDate: new DateOnly(2026, 12, 1)),
            new Shape("DueDateChanged", OldDueDate: new DateOnly(2026, 12, 1), NewDueDate: new DateOnly(2026, 12, 1)),
            new Shape("AssigneeChanged", OldAssigneeId: admin.Id),
            new Shape("AssigneeChanged", OldAssigneeId: admin.Id, NewAssigneeId: admin.Id),
        })
            Assert.Equal(PostgresErrorCodes.CheckViolation, await Insert(db, task.Id, manager.Id, shape));

        // The rejected rows were not stored.
        Assert.Equal(7, await db.TaskHistoryEntries.AsNoTracking().CountAsync());
    }

    private sealed record Shape(string EventType, string? OldStatus = null, string? NewStatus = null,
        string? OldPriority = null, string? NewPriority = null, DateOnly? OldDueDate = null, DateOnly? NewDueDate = null,
        Guid? OldAssigneeId = null, Guid? NewAssigneeId = null);

    // Returns the PostgreSQL error code of a rejected insert and null for an accepted one.
    private static async Task<string?> Insert(AppDbContext db, Guid taskId, Guid actorId, Shape shape)
    {
        await db.Database.OpenConnectionAsync();
        try
        {
            await using var command = db.Database.GetDbConnection().CreateCommand();
            command.CommandText = """
                INSERT INTO "TaskHistoryEntries" ("Id", "TaskId", "ActorId", "EventType", "OldStatus", "NewStatus", "OldPriority", "NewPriority", "OldDueDate", "NewDueDate", "OldAssigneeId", "NewAssigneeId", "CreatedAt")
                VALUES (@id, @taskId, @actorId, @eventType, @oldStatus, @newStatus, @oldPriority, @newPriority, @oldDueDate, @newDueDate, @oldAssigneeId, @newAssigneeId, now())
                """;
            command.Parameters.Add(new NpgsqlParameter("id", NpgsqlDbType.Uuid) { Value = Guid.NewGuid() });
            command.Parameters.Add(new NpgsqlParameter("taskId", NpgsqlDbType.Uuid) { Value = taskId });
            command.Parameters.Add(new NpgsqlParameter("actorId", NpgsqlDbType.Uuid) { Value = actorId });
            command.Parameters.Add(new NpgsqlParameter("eventType", NpgsqlDbType.Varchar) { Value = shape.EventType });
            command.Parameters.Add(new NpgsqlParameter("oldStatus", NpgsqlDbType.Varchar) { Value = shape.OldStatus ?? (object)DBNull.Value });
            command.Parameters.Add(new NpgsqlParameter("newStatus", NpgsqlDbType.Varchar) { Value = shape.NewStatus ?? (object)DBNull.Value });
            command.Parameters.Add(new NpgsqlParameter("oldPriority", NpgsqlDbType.Varchar) { Value = shape.OldPriority ?? (object)DBNull.Value });
            command.Parameters.Add(new NpgsqlParameter("newPriority", NpgsqlDbType.Varchar) { Value = shape.NewPriority ?? (object)DBNull.Value });
            command.Parameters.Add(new NpgsqlParameter("oldDueDate", NpgsqlDbType.Date) { Value = shape.OldDueDate ?? (object)DBNull.Value });
            command.Parameters.Add(new NpgsqlParameter("newDueDate", NpgsqlDbType.Date) { Value = shape.NewDueDate ?? (object)DBNull.Value });
            command.Parameters.Add(new NpgsqlParameter("oldAssigneeId", NpgsqlDbType.Uuid) { Value = shape.OldAssigneeId ?? (object)DBNull.Value });
            command.Parameters.Add(new NpgsqlParameter("newAssigneeId", NpgsqlDbType.Uuid) { Value = shape.NewAssigneeId ?? (object)DBNull.Value });
            try { await command.ExecuteNonQueryAsync(); return null; }
            catch (PostgresException exception) { return exception.SqlState; }
        }
        finally { await db.Database.CloseConnectionAsync(); }
    }
}
