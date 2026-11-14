using System.Security.Claims;
using SchoolCRM.Api.Authentication;
using SchoolCRM.Application.Tasks;

namespace SchoolCRM.Api.Tasks;

public static class WorkTaskEndpoints
{
    public static void MapWorkTaskEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var reads = endpoints.MapGroup("/api/work-tasks").WithTags("WorkTasks").RequireAuthorization(AuthorizationPolicies.WorkTaskReader);
        reads.MapGet("/", async ([AsParameters] WorkTaskListQuery query, ClaimsPrincipal user, IWorkTaskService tasks, CancellationToken token) =>
        {
            if (!UserId(user, out var id)) return Results.Unauthorized();
            var errors = query.Validate();
            if (errors.Count != 0) return Results.ValidationProblem(errors);
            var scope = query.Scope ?? (user.IsInRole(AuthorizationPolicies.Manager) ? "created" : "assigned");
            if (!user.IsInRole(scope == "created" ? AuthorizationPolicies.Manager : AuthorizationPolicies.Admin)) return Results.Forbid();
            return Results.Ok(await tasks.ListAsync(id, query with { Scope = scope }, token));
        }).WithSummary("Свои поручения: фильтры priority/dueFrom/dueTo/overdueOnly, sort=createdDesc|urgency")
            .Produces<WorkTaskPage>().ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403);
        reads.MapGet("/{id}", async (string id, ClaimsPrincipal user, IWorkTaskService tasks, CancellationToken token) =>
        {
            if (!Guid.TryParse(id, out var key) || key == Guid.Empty) return Results.ValidationProblem(new Dictionary<string, string[]> { ["Id"] = ["Укажите непустой UUID."] });
            if (!UserId(user, out var userId)) return Results.Unauthorized();
            var value = await tasks.GetAsync(key, userId, user.IsInRole(AuthorizationPolicies.Manager), user.IsInRole(AuthorizationPolicies.Admin), token);
            return value is null ? Results.Problem(statusCode: 404, title: "Поручение не найдено.") : Results.Ok(value);
        }).WithSummary("Карточка своего созданного либо назначенного поручения")
            .Produces<WorkTaskDetail>().ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);
        var manager = endpoints.MapGroup("/api/work-tasks").WithTags("WorkTasks").RequireAuthorization(AuthorizationPolicies.Manager);
        manager.MapGet("/assignees", async ([AsParameters] WorkTaskLookupQuery query, IWorkTaskService tasks, CancellationToken token) =>
        {
            var errors = query.Validate();
            return errors.Count != 0 ? Results.ValidationProblem(errors) : Results.Ok(await tasks.AssigneesAsync(query, token));
        }).WithSummary("Активные Admin: UUID/имя; серверные поиск и страницы")
            .Produces<WorkTaskAssigneePage>().ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403);
        manager.MapGet("/equipment", async ([AsParameters] WorkTaskLookupQuery query, IWorkTaskService tasks, CancellationToken token) =>
        {
            var errors = query.Validate();
            return errors.Count != 0 ? Results.ValidationProblem(errors) : Results.Ok(await tasks.EquipmentAsync(query, token));
        }).WithSummary("Выбор оборудования для поручения: UUID/название/номер кабинета")
            .Produces<WorkTaskEquipmentPage>().ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403);
        manager.MapPost("/", async (CreateWorkTaskRequest request, ClaimsPrincipal user, IWorkTaskService tasks, CancellationToken token) =>
        {
            if (!UserId(user, out var authorId)) return Results.Unauthorized();
            var result = await tasks.CreateAsync(authorId, request, token);
            return result.Error switch
            {
                WorkTaskError.Validation => Results.ValidationProblem(result.Errors!),
                WorkTaskError.InvalidAssignee => Results.Problem(statusCode: 409, title: "Исполнитель больше недоступен. Выберите активного IT-администратора."),
                WorkTaskError.Conflict => Results.Problem(statusCode: 409, title: "Связанные данные изменились. Проверьте исполнителя и оборудование."),
                _ => Results.Created($"/api/work-tasks/{result.Value!.Id}", result.Value)
            };
        }).AddEndpointFilter<CsrfValidationFilter>().WithSummary("Создать поручение: активный Admin, приоритет, календарный срок; статус New")
            .Produces<WorkTaskDetail>(201).ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403).ProducesProblem(409);

        endpoints.MapPut("/api/work-tasks/{id}/status", async (string id, ChangeWorkTaskStatusRequest request,
            ClaimsPrincipal user, IWorkTaskService tasks, CancellationToken token) =>
        {
            if (!Guid.TryParse(id, out var key) || key == Guid.Empty)
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["Id"] = ["Укажите непустой UUID."] });
            if (!UserId(user, out var actorId)) return Results.Unauthorized();
            var result = await tasks.ChangeStatusAsync(key, actorId, request, token);
            return result.Error switch
            {
                WorkTaskError.Validation => Results.ValidationProblem(result.Errors!),
                WorkTaskError.NotFound => Results.Problem(statusCode: 404, title: "Поручение не найдено."),
                WorkTaskError.StaleVersion => Results.Problem(statusCode: 409, title: "Поручение изменилось. Обновите данные.",
                    extensions: new Dictionary<string, object?> { ["code"] = "work_task_stale_version" }),
                WorkTaskError.InvalidTransition => Results.Problem(statusCode: 409, title: "Переход из текущего статуса недоступен.",
                    extensions: new Dictionary<string, object?> { ["code"] = "work_task_invalid_transition" }),
                WorkTaskError.Conflict => Results.Problem(statusCode: 409, title: "Параллельное изменение поручения. Обновите данные.",
                    extensions: new Dictionary<string, object?> { ["code"] = "work_task_conflict" }),
                _ => Results.Ok(result.Value)
            };
        }).RequireAuthorization(AuthorizationPolicies.Admin).AddEndpointFilter<CsrfValidationFilter>()
            .WithTags("WorkTasks").WithSummary("Рабочий статус личного назначения Admin; expected xmin version, без повторного открытия и отмены")
            .Produces<WorkTaskDetail>().ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(409);

        manager.MapPut("/{id}/management", async (string id, ManageWorkTaskRequest request, ClaimsPrincipal user,
            IWorkTaskService tasks, CancellationToken token) =>
        {
            if (!Guid.TryParse(id, out var key) || key == Guid.Empty)
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["Id"] = ["Укажите непустой UUID."] });
            if (!UserId(user, out var managerId)) return Results.Unauthorized();
            var result = await tasks.UpdateManagementAsync(key, managerId, request, token);
            return result.Error switch
            {
                WorkTaskError.Validation => Results.ValidationProblem(result.Errors!),
                WorkTaskError.NotFound => Results.Problem(statusCode: 404, title: "Поручение не найдено."),
                WorkTaskError.InvalidAssignee => Results.Problem(statusCode: 409, title: "Исполнитель больше недоступен. Выберите активного IT-администратора.",
                    extensions: new Dictionary<string, object?> { ["code"] = "work_task_invalid_assignee" }),
                WorkTaskError.StaleVersion => Results.Problem(statusCode: 409, title: "Поручение изменилось. Обновите данные.",
                    extensions: new Dictionary<string, object?> { ["code"] = "work_task_stale_version" }),
                WorkTaskError.Conflict => Results.Problem(statusCode: 409, title: "Связанные данные изменились. Проверьте исполнителя."),
                _ => Results.Ok(result.Value)
            };
        }).AddEndpointFilter<CsrfValidationFilter>()
            .WithSummary("Контроль руководителя: приоритет, календарный срок и активный Admin-исполнитель своего поручения")
            .Produces<WorkTaskDetail>().ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(409);

        manager.MapPost("/{id}/cancel", async (string id, CancelWorkTaskRequest request, ClaimsPrincipal user,
            IWorkTaskService tasks, CancellationToken token) =>
        {
            if (!Guid.TryParse(id, out var key) || key == Guid.Empty)
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["Id"] = ["Укажите непустой UUID."] });
            if (!UserId(user, out var managerId)) return Results.Unauthorized();
            var result = await tasks.CancelAsync(key, managerId, request, token);
            return result.Error switch
            {
                WorkTaskError.Validation => Results.ValidationProblem(result.Errors!),
                WorkTaskError.NotFound => Results.Problem(statusCode: 404, title: "Поручение не найдено."),
                WorkTaskError.StaleVersion => Results.Problem(statusCode: 409, title: "Поручение изменилось. Обновите данные.",
                    extensions: new Dictionary<string, object?> { ["code"] = "work_task_stale_version" }),
                WorkTaskError.InvalidTransition => Results.Problem(statusCode: 409, title: "Отменить выполненное поручение нельзя.",
                    extensions: new Dictionary<string, object?> { ["code"] = "work_task_invalid_transition" }),
                WorkTaskError.Conflict => Results.Problem(statusCode: 409, title: "Связанные данные изменились. Проверьте поручение."),
                _ => Results.Ok(result.Value)
            };
        }).AddEndpointFilter<CsrfValidationFilter>()
            .WithSummary("Отмена активного поручения руководителем; выполненное поручение не отменяется")
            .Produces<WorkTaskDetail>().ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(409);
    }

    private static bool UserId(ClaimsPrincipal user, out Guid id)
        => Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out id) && id != Guid.Empty;
}
