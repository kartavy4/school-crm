using Microsoft.EntityFrameworkCore;
using Npgsql;
using SchoolCRM.Application.Tasks;
using SchoolCRM.Domain.Tasks;
using SchoolCRM.Infrastructure.Persistence;
using SchoolCRM.Infrastructure.Users;
using TaskStatus = SchoolCRM.Domain.Tasks.TaskStatus;

namespace SchoolCRM.Infrastructure.Tasks;

// Manager control and read-only activity of an assignment. Every write keeps the parent row locked
// and the history event in the same transaction as the change it describes.
public sealed partial class WorkTaskService
{
    public async Task<WorkTaskResult> UpdateManagementAsync(Guid id, Guid managerId, ManageWorkTaskRequest request, CancellationToken token)
    {
        var errors = request.Validate();
        if (errors.Count != 0) return new(Error: WorkTaskError.Validation, Errors: errors);
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        try
        {
            // The parent row is locked before anything else: ownership and the expected version are rechecked under that lock.
            if (!await LockOwnedTaskAsync(id, managerId, token)) return new(Error: WorkTaskError.NotFound);
            var task = await db.WorkTasks.SingleAsync(t => t.Id == id, token);
            if (db.Entry(task).Property<uint>("Version").CurrentValue != request.Version) return new(Error: WorkTaskError.StaleVersion);
            var priority = request.GetPriority();
            var assignedToId = request.AssignedToId!.Value;
            // Only a new assignee is validated and locked; an unchanged inactive assignee must not block the other fields.
            if (assignedToId != task.AssignedToId && !await AdminAssignmentLock.AcquireAsync(db, assignedToId, token))
                return new(Error: WorkTaskError.InvalidAssignee);
            var utcNow = calendar.UtcNow;
            var change = task.UpdateManagement(priority, request.DueDate!.Value, assignedToId, utcNow);
            if (!change.AnyChanged)
            {
                // A no-op writes nothing: no UPDATE, no timestamp, no history and no new version.
                var unchanged = await GetAsync(id, managerId, true, false, token);
                await transaction.CommitAsync(token);
                return new(unchanged);
            }
            if (change.PriorityChanged)
                db.TaskHistoryEntries.Add(TaskHistoryEntry.PriorityChanged(id, managerId, change.OldPriority, priority, utcNow)!);
            if (change.DueDateChanged)
                db.TaskHistoryEntries.Add(TaskHistoryEntry.DueDateChanged(id, managerId, change.OldDueDate, task.DueDate, utcNow)!);
            if (change.AssigneeChanged)
                db.TaskHistoryEntries.Add(TaskHistoryEntry.AssigneeChanged(id, managerId, change.OldAssignedToId, assignedToId, utcNow)!);
            await db.SaveChangesAsync(token);
            var value = await GetAsync(id, managerId, true, false, token);
            await transaction.CommitAsync(token);
            return new(value);
        }
        catch (DbUpdateConcurrencyException) { return new(Error: WorkTaskError.StaleVersion); }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.ForeignKeyViolation, ConstraintName: "FK_WorkTasks_AspNetUsers_AssignedToId" })
        { return new(Error: WorkTaskError.Conflict); }
        catch (Exception exception) when (exception is PostgresException { SqlState: PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.SerializationFailure }
            || exception is DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.SerializationFailure } })
        { return new(Error: WorkTaskError.Conflict); }
    }

    public async Task<WorkTaskResult> CancelAsync(Guid id, Guid managerId, CancelWorkTaskRequest request, CancellationToken token)
    {
        var errors = request.Validate();
        if (errors.Count != 0) return new(Error: WorkTaskError.Validation, Errors: errors);
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        try
        {
            if (!await LockOwnedTaskAsync(id, managerId, token)) return new(Error: WorkTaskError.NotFound);
            var task = await db.WorkTasks.SingleAsync(t => t.Id == id, token);
            if (db.Entry(task).Property<uint>("Version").CurrentValue != request.Version) return new(Error: WorkTaskError.StaleVersion);
            var utcNow = calendar.UtcNow;
            var oldStatus = task.Status;
            var outcome = task.Cancel(utcNow);
            if (outcome == WorkTaskCancelOutcome.InvalidTransition) return new(Error: WorkTaskError.InvalidTransition);
            if (outcome == WorkTaskCancelOutcome.Changed)
            {
                db.TaskHistoryEntries.Add(TaskHistoryEntry.StatusChanged(id, managerId, oldStatus, TaskStatus.Cancelled, utcNow)!);
                await db.SaveChangesAsync(token);
            }
            var value = await GetAsync(id, managerId, true, false, token);
            await transaction.CommitAsync(token);
            return new(value);
        }
        catch (DbUpdateConcurrencyException) { return new(Error: WorkTaskError.StaleVersion); }
        catch (Exception exception) when (exception is PostgresException { SqlState: PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.SerializationFailure }
            || exception is DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.SerializationFailure } })
        { return new(Error: WorkTaskError.Conflict); }
    }

    public async Task<TaskCommentPage?> CommentsAsync(Guid id, Guid userId, bool manager, bool admin, TaskActivityQuery query, CancellationToken token)
    {
        if (!await Visible(id, userId, manager, admin).AnyAsync(token)) return null;
        var comments = db.TaskComments.AsNoTracking().Where(c => c.TaskId == id);
        var count = await comments.CountAsync(token);
        var items = await (from c in comments
            join author in db.Users.AsNoTracking() on c.AuthorId equals author.Id
            orderby c.CreatedAt descending, c.Id descending
            select new TaskCommentResponse(c.Id, c.Text, new WorkTaskPerson(author.Id, author.DisplayName), c.CreatedAt))
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToListAsync(token);
        return new(items, query.Page, query.PageSize, count);
    }

    public async Task<TaskCommentResult> AddCommentAsync(Guid id, Guid userId, bool manager, bool admin, CreateTaskCommentRequest request, CancellationToken token)
    {
        var errors = request.Validate();
        if (errors.Count != 0) return new(Error: WorkTaskError.Validation, Errors: errors);
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        try
        {
            // A shared lock on the parent row keeps a concurrent reassignment from revoking access after the check.
            if (!await LockTaskRowAsync(id, token)) return new(Error: WorkTaskError.NotFound);
            if (!await Visible(id, userId, manager, admin).AnyAsync(token)) return new(Error: WorkTaskError.NotFound);
            var comment = TaskComment.Create(id, userId, request.Text, calendar.UtcNow);
            db.TaskComments.Add(comment);
            await db.SaveChangesAsync(token);
            var value = await CommentRowAsync(comment.Id, token);
            await transaction.CommitAsync(token);
            return new(value);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.ForeignKeyViolation, ConstraintName: "FK_TaskComments_WorkTasks_TaskId" or "FK_TaskComments_AspNetUsers_AuthorId" })
        { return new(Error: WorkTaskError.Conflict); }
        catch (Exception exception) when (exception is PostgresException { SqlState: PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.SerializationFailure }
            || exception is DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.SerializationFailure } })
        { return new(Error: WorkTaskError.Conflict); }
    }

    public async Task<TaskHistoryPage?> HistoryAsync(Guid id, Guid userId, bool manager, bool admin, TaskActivityQuery query, CancellationToken token)
    {
        if (!await Visible(id, userId, manager, admin).AnyAsync(token)) return null;
        var history = db.TaskHistoryEntries.AsNoTracking().Where(h => h.TaskId == id);
        var count = await history.CountAsync(token);
        var items = await (from h in history
            join actor in db.Users.AsNoTracking() on h.ActorId equals actor.Id
            join oldUser in db.Users.AsNoTracking() on h.OldAssigneeId equals oldUser.Id into oldUsers
            from oldUser in oldUsers.DefaultIfEmpty()
            join newUser in db.Users.AsNoTracking() on h.NewAssigneeId equals newUser.Id into newUsers
            from newUser in newUsers.DefaultIfEmpty()
            orderby h.CreatedAt descending, h.Id descending
            select new TaskHistoryResponse(h.Id, h.EventType.ToString(), new WorkTaskPerson(actor.Id, actor.DisplayName), h.CreatedAt,
                h.OldStatus == null ? null : h.OldStatus.ToString(), h.NewStatus == null ? null : h.NewStatus.ToString(),
                h.OldPriority == null ? null : h.OldPriority.ToString(), h.NewPriority == null ? null : h.NewPriority.ToString(),
                h.OldDueDate, h.NewDueDate,
                oldUser == null ? null : new WorkTaskPerson(oldUser.Id, oldUser.DisplayName),
                newUser == null ? null : new WorkTaskPerson(newUser.Id, newUser.DisplayName)))
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToListAsync(token);
        return new(items, query.Page, query.PageSize, count);
    }

    private IQueryable<WorkTask> Visible(Guid id, Guid userId, bool manager, bool admin) =>
        db.WorkTasks.AsNoTracking().Where(t => t.Id == id &&
            ((manager && t.CreatedById == userId) || (admin && t.AssignedToId == userId)));

    // FOR UPDATE keeps the expected version and the ownership stable until the transaction ends.
    private async Task<bool> LockOwnedTaskAsync(Guid id, Guid managerId, CancellationToken token)
    {
        var rows = await db.Database.SqlQuery<long>($"SELECT xmin::text::bigint AS \"Value\" FROM \"WorkTasks\" WHERE \"Id\" = {id} AND \"CreatedById\" = {managerId} FOR UPDATE").ToListAsync(token);
        return rows.Count == 1;
    }

    // FOR SHARE blocks a concurrent reassignment without changing the row itself.
    private async Task<bool> LockTaskRowAsync(Guid id, CancellationToken token)
    {
        var rows = await db.Database.SqlQuery<long>($"SELECT xmin::text::bigint AS \"Value\" FROM \"WorkTasks\" WHERE \"Id\" = {id} FOR SHARE").ToListAsync(token);
        return rows.Count == 1;
    }

    private async Task<TaskCommentResponse> CommentRowAsync(Guid commentId, CancellationToken token)
    {
        var row = await (from c in db.TaskComments.AsNoTracking()
            join author in db.Users.AsNoTracking() on c.AuthorId equals author.Id
            where c.Id == commentId
            select new TaskCommentResponse(c.Id, c.Text, new WorkTaskPerson(author.Id, author.DisplayName), c.CreatedAt))
            .SingleAsync(token);
        return row;
    }
}
