using SchoolCRM.Api.Authentication;
using SchoolCRM.Application.Classrooms;

namespace SchoolCRM.Api.Classrooms;

public static class ClassroomEndpoints
{
    public static void MapClassroomEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/classrooms").WithTags("Classrooms").RequireAuthorization();
        group.MapGet("/", async ([AsParameters] ClassroomListQuery query, IClassroomService classrooms, CancellationToken token) =>
        {
            var errors = query.Validate();
            return errors.Count != 0 ? Results.ValidationProblem(errors) : Results.Ok(await classrooms.ListAsync(query, token));
        }).WithSummary("Найти кабинеты; сортировка по номеру и id")
            .Produces<ClassroomPage>().ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403);

        group.MapGet("/{id}", async (string id, IClassroomService classrooms, CancellationToken token) =>
        {
            if (!ValidId(id, out var key)) return InvalidId();
            var classroom = await classrooms.GetAsync(key, token);
            return classroom is null ? Results.Problem(statusCode: 404, title: "Кабинет не найден.") : Results.Ok(classroom);
        }).WithSummary("Получить сведения о кабинете")
            .Produces<ClassroomResponse>().ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);

        group.MapPost("/", async (CreateClassroomRequest request, IClassroomService classrooms, CancellationToken token)
            => ToHttp(await classrooms.CreateAsync(request, token), created: true))
            .RequireAuthorization(AuthorizationPolicies.Admin).AddEndpointFilter<CsrfValidationFilter>()
            .WithSummary("Создать кабинет")
            .Produces<ClassroomResponse>(201).ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403).ProducesProblem(409);

        group.MapPut("/{id}", async (string id, UpdateClassroomRequest request, IClassroomService classrooms, CancellationToken token)
            => !ValidId(id, out var key) ? InvalidId() : ToHttp(await classrooms.UpdateAsync(key, request, token)))
            .RequireAuthorization(AuthorizationPolicies.Admin).AddEndpointFilter<CsrfValidationFilter>()
            .WithSummary("Изменить кабинет")
            .Produces<ClassroomResponse>().ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403)
            .ProducesProblem(404).ProducesProblem(409);
    }

    private static IResult ToHttp(ClassroomOperationResult result, bool created = false) => result.Error switch
    {
        ClassroomOperationError.Validation => Results.ValidationProblem(result.Errors!),
        ClassroomOperationError.NotFound => Results.Problem(statusCode: 404, title: "Кабинет не найден."),
        ClassroomOperationError.DuplicateNumber => Results.Problem(statusCode: 409, title: "Кабинет с таким номером уже существует."),
        _ when created => Results.Created($"/api/classrooms/{result.Value!.Id}", result.Value),
        _ => Results.Ok(result.Value)
    };

    private static bool ValidId(string id, out Guid key) => Guid.TryParse(id, out key) && key != Guid.Empty;
    private static IResult InvalidId() => Results.ValidationProblem(new Dictionary<string, string[]>
        { ["Id"] = ["Укажите непустой идентификатор UUID."] });
}
