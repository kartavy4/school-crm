using SchoolCRM.Application.Tasks;
using SchoolCRM.Domain.Tasks;
using Status = SchoolCRM.Domain.Tasks.TaskStatus;

namespace SchoolCRM.Infrastructure.Tasks;

// A query projection, never stored. List filters, sort and details use the same school day.
internal class WorkTaskSchedule
{
    public required WorkTask Task { get; init; }
    public bool IsActive { get; init; }
    public bool IsOverdue { get; init; }

    public static IQueryable<WorkTaskSchedule> For(IQueryable<WorkTask> tasks, DateOnly today) =>
        from task in tasks
        let active = task.Status == Status.New || task.Status == Status.InProgress || task.Status == Status.Blocked
        select new WorkTaskSchedule { Task = task, IsActive = active, IsOverdue = active && task.DueDate < today };
}

internal static class WorkTaskScheduleQuery
{
    public static IQueryable<WorkTaskSchedule> Filter(this IQueryable<WorkTaskSchedule> rows, WorkTaskListQuery query)
    {
        if (query.Priority is not null)
        {
            var priority = Enum.Parse<TaskPriority>(query.Priority);
            rows = rows.Where(r => r.Task.Priority == priority);
        }
        if (query.FromDate is { } from) rows = rows.Where(r => r.Task.DueDate >= from);
        if (query.ToDate is { } to) rows = rows.Where(r => r.Task.DueDate <= to);
        if (query.OverdueOnly == true) rows = rows.Where(r => r.IsOverdue);
        return rows;
    }

    public static IOrderedQueryable<T> Sort<T>(this IQueryable<T> rows, string? sort) where T : WorkTaskSchedule =>
        sort == "urgency"
            ? rows.OrderBy(r => r.IsActive ? (r.IsOverdue ? 0 : 1) : 2)
                .ThenBy(r => r.Task.DueDate)
                .ThenBy(r => r.Task.Priority == TaskPriority.Critical ? 0 : r.Task.Priority == TaskPriority.High ? 1 : r.Task.Priority == TaskPriority.Normal ? 2 : 3)
                .ThenByDescending(r => r.Task.CreatedAt).ThenByDescending(r => r.Task.Id)
            : rows.OrderByDescending(r => r.Task.CreatedAt).ThenByDescending(r => r.Task.Id);
}
