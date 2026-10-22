using SchoolCRM.Domain.Classrooms;

namespace SchoolCRM.Application.Classrooms;

public sealed record ClassroomResponse(Guid Id, string Number, string? Name, int? Floor, string? Description,
    DateTime CreatedAt, DateTime? UpdatedAt);

public sealed record ClassroomPage(IReadOnlyList<ClassroomResponse> Items, int Page, int PageSize, int TotalCount);

public sealed record ClassroomListQuery(int Page = 1, int PageSize = 20, string? Search = null)
{
    public Dictionary<string, string[]> Validate()
    {
        var errors = new Dictionary<string, string[]>();
        if (Page is < 1 or > 1_000_000) errors[nameof(Page)] = ["Номер страницы должен быть от 1 до 1000000."];
        if (PageSize is < 1 or > 100) errors[nameof(PageSize)] = ["Размер страницы должен быть от 1 до 100."];
        if (Search is { Length: > 256 } || Search?.Any(char.IsControl) == true)
            errors[nameof(Search)] = ["Поисковая строка должна содержать до 256 символов без управляющих символов."];
        return errors;
    }
}

public sealed record CreateClassroomRequest(string? Number, string? Name, int? Floor, string? Description)
{
    public Dictionary<string, string[]> Validate() => Classroom.Validate(Number, Name, Description);
}

public sealed record UpdateClassroomRequest(string? Number, string? Name, int? Floor, string? Description)
{
    public Dictionary<string, string[]> Validate() => Classroom.Validate(Number, Name, Description);
}

public enum ClassroomOperationError { Validation, NotFound, DuplicateNumber }

public sealed record ClassroomOperationResult(ClassroomResponse? Value, ClassroomOperationError? Error = null,
    Dictionary<string, string[]>? Errors = null);

public interface IClassroomService
{
    Task<ClassroomPage> ListAsync(ClassroomListQuery query, CancellationToken token);
    Task<ClassroomResponse?> GetAsync(Guid id, CancellationToken token);
    Task<ClassroomOperationResult> CreateAsync(CreateClassroomRequest request, CancellationToken token);
    Task<ClassroomOperationResult> UpdateAsync(Guid id, UpdateClassroomRequest request, CancellationToken token);
}
