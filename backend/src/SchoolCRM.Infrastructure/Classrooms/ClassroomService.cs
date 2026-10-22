using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SchoolCRM.Application.Classrooms;
using SchoolCRM.Domain.Classrooms;
using SchoolCRM.Infrastructure.Persistence;
using SchoolCRM.Infrastructure.Persistence.Configurations;

namespace SchoolCRM.Infrastructure.Classrooms;

public sealed class ClassroomService(AppDbContext db) : IClassroomService
{
    private static readonly Expression<Func<Classroom, ClassroomResponse>> Projection = classroom =>
        new(classroom.Id, classroom.Number, classroom.Name, classroom.Floor, classroom.Description,
            classroom.CreatedAt, classroom.UpdatedAt);

    public async Task<ClassroomPage> ListAsync(ClassroomListQuery query, CancellationToken token)
    {
        var source = db.Classrooms.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = "%" + query.Search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
            source = source.Where(classroom => EF.Functions.ILike(classroom.Number, pattern, "\\") ||
                (classroom.Name != null && EF.Functions.ILike(classroom.Name, pattern, "\\")));
        }
        var total = await source.CountAsync(token);
        var items = await source.OrderBy(classroom => classroom.Number).ThenBy(classroom => classroom.Id)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).Select(Projection).ToListAsync(token);
        return new(items, query.Page, query.PageSize, total);
    }

    public Task<ClassroomResponse?> GetAsync(Guid id, CancellationToken token)
        => db.Classrooms.AsNoTracking().Where(classroom => classroom.Id == id).Select(Projection).SingleOrDefaultAsync(token);

    public async Task<ClassroomOperationResult> CreateAsync(CreateClassroomRequest request, CancellationToken token)
    {
        var errors = request.Validate();
        if (errors.Count != 0) return new(null, ClassroomOperationError.Validation, errors);
        var classroom = Classroom.Create(request.Number, request.Name, request.Floor, request.Description);
        db.Classrooms.Add(classroom);
        return await SaveAsync(classroom, token);
    }

    public async Task<ClassroomOperationResult> UpdateAsync(Guid id, UpdateClassroomRequest request, CancellationToken token)
    {
        var errors = request.Validate();
        if (errors.Count != 0) return new(null, ClassroomOperationError.Validation, errors);
        var classroom = await db.Classrooms.SingleOrDefaultAsync(classroom => classroom.Id == id, token);
        if (classroom is null) return new(null, ClassroomOperationError.NotFound);
        classroom.Update(request.Number, request.Name, request.Floor, request.Description);
        return await SaveAsync(classroom, token);
    }

    private async Task<ClassroomOperationResult> SaveAsync(Classroom classroom, CancellationToken token)
    {
        try
        {
            await db.SaveChangesAsync(token);
            // Return persisted timestamp precision (PostgreSQL stores microseconds).
            return new(await GetAsync(classroom.Id, token));
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: ClassroomConfiguration.NumberIndex })
        {
            return new(null, ClassroomOperationError.DuplicateNumber);
        }
    }
}
