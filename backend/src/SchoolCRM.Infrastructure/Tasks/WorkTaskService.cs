using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SchoolCRM.Application.Authentication;
using SchoolCRM.Application.Tasks;
using SchoolCRM.Domain.Tasks;
using SchoolCRM.Infrastructure.Persistence;
using SchoolCRM.Infrastructure.Users;
using WorkTaskStatus = SchoolCRM.Domain.Tasks.TaskStatus;

namespace SchoolCRM.Infrastructure.Tasks;

public sealed partial class WorkTaskService(AppDbContext db, SchoolCalendar calendar) : IWorkTaskService
{
    public async Task<WorkTaskResult> CreateAsync(Guid authorId, CreateWorkTaskRequest request, CancellationToken token)
    {
        var errors = request.Validate(authorId);
        if (errors.Count != 0) return new(Error: WorkTaskError.Validation, Errors: errors);
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        try
        {
            if (!await AdminAssignmentLock.AcquireAsync(db, request.AssignedToId, token)) return new(Error: WorkTaskError.InvalidAssignee);
            if (request.EquipmentId is { } equipmentId && !await db.Equipment.AsNoTracking().AnyAsync(e => e.Id == equipmentId, token))
                return new(Error: WorkTaskError.Conflict);
            var task = WorkTask.Create(request.Title, request.Description, authorId, request.AssignedToId,
                request.GetPriority(), request.DueDate!.Value, request.EquipmentId);
            db.WorkTasks.Add(task);
            // The creation event shares the transaction and the timestamp of the assignment itself.
            db.TaskHistoryEntries.Add(TaskHistoryEntry.Created(task.Id, authorId, task.CreatedAt));
            await db.SaveChangesAsync(token);
            var value = await GetAsync(task.Id, authorId, true, false, token);
            await transaction.CommitAsync(token);
            return new(value);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.ForeignKeyViolation, ConstraintName: "FK_WorkTasks_Equipment_EquipmentId"
                or "FK_WorkTasks_AspNetUsers_CreatedById" or "FK_WorkTasks_AspNetUsers_AssignedToId" })
        { return new(Error: WorkTaskError.Conflict); }
        catch (Exception exception) when (exception is PostgresException { SqlState: PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.SerializationFailure }
            || exception is DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.SerializationFailure } })
        { return new(Error: WorkTaskError.Conflict); }
    }

    public async Task<WorkTaskResult> ChangeStatusAsync(Guid id, Guid actorId, ChangeWorkTaskStatusRequest request, CancellationToken token)
    {
        var errors = request.Validate();
        if (errors.Count != 0) return new(Error: WorkTaskError.Validation, Errors: errors);
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var task = await db.WorkTasks.SingleOrDefaultAsync(t => t.Id == id && t.AssignedToId == actorId, token);
        if (task is null) return new(Error: WorkTaskError.NotFound);
        if (db.Entry(task).Property<uint>("Version").CurrentValue != request.Version)
            return new(Error: WorkTaskError.StaleVersion);
        var utcNow = calendar.UtcNow;
        var oldStatus = task.Status;
        var change = task.ChangeStatus(Enum.Parse<WorkTaskStatus>(request.Status!), utcNow);
        if (change == WorkTaskStatusChange.InvalidTransition) return new(Error: WorkTaskError.InvalidTransition);
        try
        {
            if (change == WorkTaskStatusChange.Changed)
            {
                // The parent row is updated first and the event is written afterwards inside the same
                // transaction. The event insert takes a KEY SHARE lock on the parent row, and upgrading
                // that lock to FOR UPDATE later could deadlock with a concurrent manager transaction.
                await db.SaveChangesAsync(token);
                var history = TaskHistoryEntry.StatusChanged(id, actorId, oldStatus, task.Status, utcNow);
                if (history is not null)
                {
                    db.TaskHistoryEntries.Add(history);
                    await db.SaveChangesAsync(token);
                }
            }
            else
            {
                // Validate no-op under a row lock: no UPDATE, timestamps or xmin change.
                var versions = await db.Database.SqlQuery<long>($"SELECT xmin::text::bigint AS \"Value\" FROM \"WorkTasks\" WHERE \"Id\" = {id} AND \"AssignedToId\" = {actorId} FOR SHARE").ToListAsync(token);
                if (versions.Count != 1 || versions[0] != request.Version) return new(Error: WorkTaskError.StaleVersion);
            }
            var value = await GetAsync(id, actorId, false, true, token);
            await transaction.CommitAsync(token);
            return new(value);
        }
        catch (DbUpdateConcurrencyException) { return new(Error: WorkTaskError.StaleVersion); }
        catch (Exception exception) when (exception is PostgresException { SqlState: PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.SerializationFailure }
            || exception is DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.SerializationFailure } })
        { return new(Error: WorkTaskError.Conflict); }
    }

    public async Task<WorkTaskPage> ListAsync(Guid userId, WorkTaskListQuery query, CancellationToken token)
    {
        // Endpoint validates the role for this exact scope before any SQL. Ownership precedes count/filter/page.
        var tasks = db.WorkTasks.AsNoTracking().Where(t => query.Scope == "created" ? t.CreatedById == userId : t.AssignedToId == userId);
        var rows = WorkTaskSchedule.For(tasks, calendar.Today).Filter(query);
        var count = await rows.CountAsync(token);
        var items = await WithLabels(rows).Sort(query.Sort).Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .Select(r => new WorkTaskListItem(r.Task.Id, r.Task.Title, r.Task.Priority.ToString(), r.Task.Status.ToString(),
                r.Task.DueDate, r.Task.CreatedAt, new WorkTaskPerson(r.Task.CreatedById, r.AuthorName),
                new WorkTaskPerson(r.Task.AssignedToId, r.AssigneeName), r.Task.EquipmentId == null ? null :
                    new WorkTaskEquipment(r.Task.EquipmentId.Value, r.EquipmentName!, r.ClassroomNumber),
                r.IsOverdue, EF.Property<uint>(r.Task, "Version"))).ToListAsync(token);
        return new(items, query.Page, query.PageSize, count);
    }

    public Task<WorkTaskDetail?> GetAsync(Guid id, Guid userId, bool manager, bool admin, CancellationToken token)
        => WithLabels(WorkTaskSchedule.For(db.WorkTasks.AsNoTracking().Where(t => t.Id == id &&
            ((manager && t.CreatedById == userId) || (admin && t.AssignedToId == userId))), calendar.Today))
            .Select(Detail).SingleOrDefaultAsync(token);

    public async Task<WorkTaskAssigneePage> AssigneesAsync(WorkTaskLookupQuery query, CancellationToken token)
    {
        var users = db.Users.AsNoTracking().Where(u => u.IsActive &&
            (from membership in db.UserRoles join role in db.Roles on membership.RoleId equals role.Id
             where membership.UserId == u.Id && role.Name == AppRoles.Admin select membership).Any());
        if (query.SearchText is { } text) { var pattern = Pattern(text); users = users.Where(u => EF.Functions.ILike(u.DisplayName, pattern, "\\")); }
        var count = await users.CountAsync(token);
        var items = await users.OrderBy(u => u.DisplayName).ThenBy(u => u.Id).Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize).Select(u => new WorkTaskPerson(u.Id, u.DisplayName)).ToListAsync(token);
        return new(items, query.Page, query.PageSize, count);
    }

    public async Task<WorkTaskEquipmentPage> EquipmentAsync(WorkTaskLookupQuery query, CancellationToken token)
    {
        var devices = from device in db.Equipment.AsNoTracking()
            join room in db.Classrooms.AsNoTracking() on device.ClassroomId equals room.Id into rooms
            from room in rooms.DefaultIfEmpty()
            select new { device.Id, device.Name, ClassroomNumber = room == null ? null : room.Number };
        if (query.SearchText is { } text)
        {
            var pattern = Pattern(text);
            devices = devices.Where(e => EF.Functions.ILike(e.Name, pattern, "\\") ||
                (e.ClassroomNumber != null && EF.Functions.ILike(e.ClassroomNumber, pattern, "\\")));
        }
        var count = await devices.CountAsync(token);
        var items = await devices.OrderBy(e => e.Name).ThenBy(e => e.Id).Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .Select(e => new WorkTaskEquipment(e.Id, e.Name, e.ClassroomNumber)).ToListAsync(token);
        return new(items, query.Page, query.PageSize, count);
    }

    private static string Pattern(string text) => "%" + text.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
    private IQueryable<ReadRow> WithLabels(IQueryable<WorkTaskSchedule> rows) =>
        from schedule in rows
        let task = schedule.Task
        join author in db.Users.AsNoTracking() on task.CreatedById equals author.Id
        join assignee in db.Users.AsNoTracking() on task.AssignedToId equals assignee.Id
        join device in db.Equipment.AsNoTracking() on task.EquipmentId equals device.Id into devices
        from device in devices.DefaultIfEmpty()
        join room in db.Classrooms.AsNoTracking() on device.ClassroomId equals room.Id into rooms
        from room in rooms.DefaultIfEmpty()
        select new ReadRow { Task = task, IsActive = schedule.IsActive, IsOverdue = schedule.IsOverdue, AuthorName = author.DisplayName, AssigneeName = assignee.DisplayName,
            EquipmentName = device == null ? null : device.Name, ClassroomNumber = room == null ? null : room.Number };

    private static readonly Expression<Func<ReadRow, WorkTaskDetail>> Detail = r => new WorkTaskDetail(
        r.Task.Id, r.Task.Title, r.Task.Description, r.Task.Priority.ToString(), r.Task.Status.ToString(), r.Task.DueDate,
        r.Task.CreatedAt, r.Task.UpdatedAt, r.Task.CompletedAt, new WorkTaskPerson(r.Task.CreatedById, r.AuthorName),
        new WorkTaskPerson(r.Task.AssignedToId, r.AssigneeName), r.Task.EquipmentId == null ? null :
            new WorkTaskEquipment(r.Task.EquipmentId.Value, r.EquipmentName!, r.ClassroomNumber), r.IsOverdue, EF.Property<uint>(r.Task, "Version"));
    private sealed class ReadRow : WorkTaskSchedule
    {
        public string AuthorName { get; init; } = null!;
        public string AssigneeName { get; init; } = null!;
        public string? EquipmentName { get; init; }
        public string? ClassroomNumber { get; init; }
    }
}
