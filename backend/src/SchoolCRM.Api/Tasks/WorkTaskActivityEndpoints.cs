using System.Security.Claims;
using SchoolCRM.Api.Authentication;
using SchoolCRM.Application.Tasks;

namespace SchoolCRM.Api.Tasks;

// Comments and history of an assignment. Access repeats the ownership rule of the assignment card.
public static class WorkTaskActivityEndpoints
{
    public static void MapWorkTaskActivityEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var reads = endpoints.MapGroup("/api/work-tasks").WithTags("WorkTasks").RequireAuthorization(AuthorizationPolicies.WorkTaskReader);
        reads.MapGet("/{id}/comments", async (string id, [AsParameters] TaskActivityQuery query, ClaimsPrincipal user,
            IWorkTaskService tasks, CancellationToken token) =>
        {
            if (!Guid.TryParse(id, out var key) || key == Guid.Empty)
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["Id"] = ["Укажите непустой UUID."] });
            if (!UserId(user, out var userId)) return Results.Unauthorized();
            var errors = query.Validate();
            if (errors.Count != 0) return Results.ValidationProblem(errors);
            var value = await tasks.CommentsAsync(key, userId, user.IsInRole(AuthorizationPolicies.Manager),
                user.IsInRole(AuthorizationPolicies.Admin), query, token);
            return value is null ? Results.Problem(statusCode: 404, title: "Поручение не найдено.") : Results.Ok(value);
        }).WithSummary("Комментарии своего созданного либо назначенного поручения; серверная пагинация")
            .Produces<TaskCommentPage>().ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);
        reads.MapPost("/{id}/comments", async (string id, CreateTaskCommentRequest request, ClaimsPrincipal user,
            IWorkTaskService tasks, CancellationToken token) =>
        {
            if (!Guid.TryParse(id, out var key) || key == Guid.Empty)
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["Id"] = ["Укажите непустой UUID."] });
            if (!UserId(user, out var userId)) return Results.Unauthorized();
            var result = await tasks.AddCommentAsync(key, userId, user.IsInRole(AuthorizationPolicies.Manager),
                user.IsInRole(AuthorizationPolicies.Admin), request, token);
            return result.Error switch
            {
                WorkTaskError.Validation => Results.ValidationProblem(result.Errors!),
                WorkTaskError.NotFound => Results.Problem(statusCode: 404, title: "Поручение не найдено."),
                WorkTaskError.Conflict => Results.Problem(statusCode: 409, title: "Комментарий сохранить не удалось. Проверьте поручение."),
                _ => Results.Created($"/api/work-tasks/{key}/comments", result.Value)
            };
        }).AddEndpointFilter<CsrfValidationFilter>()
            .WithSummary("Добавить комментарий к своему созданному либо назначенному поручению")
            .Produces<TaskCommentResponse>(201).ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(409);
        reads.MapGet("/{id}/history", async (string id, [AsParameters] TaskActivityQuery query, ClaimsPrincipal user,
            IWorkTaskService tasks, CancellationToken token) =>
        {
            if (!Guid.TryParse(id, out var key) || key == Guid.Empty)
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["Id"] = ["Укажите непустой UUID."] });
            if (!UserId(user, out var userId)) return Results.Unauthorized();
            var errors = query.Validate();
            if (errors.Count != 0) return Results.ValidationProblem(errors);
            var value = await tasks.HistoryAsync(key, userId, user.IsInRole(AuthorizationPolicies.Manager),
                user.IsInRole(AuthorizationPolicies.Admin), query, token);
            return value is null ? Results.Problem(statusCode: 404, title: "Поручение не найдено.") : Results.Ok(value);
        }).WithSummary("История событий своего созданного либо назначенного поручения; серверная пагинация")
            .Produces<TaskHistoryPage>().ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);
    }

    private static bool UserId(ClaimsPrincipal user, out Guid id)
        => Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out id) && id != Guid.Empty;
}
