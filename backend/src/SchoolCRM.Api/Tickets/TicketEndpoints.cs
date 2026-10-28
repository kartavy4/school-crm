using System.Security.Claims;
using SchoolCRM.Api.Authentication;
using SchoolCRM.Application.Tickets;

namespace SchoolCRM.Api.Tickets;

public static partial class TicketEndpoints
{
    public static void MapTicketEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapTicketActivityEndpoints();
        endpoints.MapTicketAttachmentEndpoints();
        var reads = endpoints.MapGroup("/api/tickets").WithTags("Tickets").RequireAuthorization(AuthorizationPolicies.TicketReader);
        reads.MapGet("/", async ([AsParameters] TicketListQuery query, ClaimsPrincipal user, ITicketService tickets, CancellationToken token) =>
        {
            if (!UserId(user, out var userId)) return Results.Unauthorized();
            var errors = query.Validate();
            return errors.Count != 0 ? Results.ValidationProblem(errors) : Results.Ok(await tickets.ListAsync(userId, user.IsInRole(AuthorizationPolicies.Admin), query, token));
        }).WithSummary("Список разрешённых заявок: поиск, фильтры, страницы; CreatedAt DESC, Id DESC")
            .Produces<TicketPage>().ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403);
        reads.MapGet("/{id}", async (string id, ClaimsPrincipal user, ITicketService tickets, CancellationToken token) =>
        {
            if (!ValidId(id, out var key)) return InvalidId();
            if (!UserId(user, out var userId)) return Results.Unauthorized();
            var value = await tickets.GetAsync(key, userId, user.IsInRole(AuthorizationPolicies.Admin), token);
            return value is null ? Results.Problem(statusCode: 404, title: "Заявка не найдена.") : Results.Ok(value);
        }).WithSummary("Карточка разрешённой заявки с версией для обработки")
            .Produces<TicketResponse>().ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);
        var admin = endpoints.MapGroup("/api/tickets").WithTags("Tickets").RequireAuthorization(AuthorizationPolicies.Admin);
        admin.MapGet("/assignees", async ([AsParameters] TicketAssigneeQuery query, ITicketService tickets, CancellationToken token) =>
        {
            var errors = query.Validate();
            return errors.Count != 0 ? Results.ValidationProblem(errors) : Results.Ok(await tickets.AssigneesAsync(query, token));
        }).WithSummary("Активные Admin: только UUID и отображаемое имя, серверные поиск и страницы")
            .Produces<TicketAssigneePage>().ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403);
        admin.MapPut("/{id}/status", async (string id, ChangeTicketStatusRequest request, ClaimsPrincipal user, ITicketService tickets, CancellationToken token)
            => !ValidId(id, out var key) ? InvalidId() : !UserId(user, out var actorId) ? Results.Unauthorized() : UpdateResult(await tickets.ChangeStatusAsync(key, actorId, request, token)))
            .AddEndpointFilter<CsrfValidationFilter>().WithSummary("Изменить статус: каноническое имя и ожидаемая version")
            .Produces<TicketResponse>().ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(409);
        admin.MapPut("/{id}/priority", async (string id, ChangeTicketPriorityRequest request, ClaimsPrincipal user, ITicketService tickets, CancellationToken token)
            => !ValidId(id, out var key) ? InvalidId() : !UserId(user, out var actorId) ? Results.Unauthorized() : UpdateResult(await tickets.ChangePriorityAsync(key, actorId, request, token)))
            .AddEndpointFilter<CsrfValidationFilter>().WithSummary("Изменить приоритет: каноническое имя и ожидаемая version")
            .Produces<TicketResponse>().ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(409);
        admin.MapPut("/{id}/assignee", async (string id, AssignTicketRequest request, ClaimsPrincipal user, ITicketService tickets, CancellationToken token)
            => !ValidId(id, out var key) ? InvalidId() : !UserId(user, out var actorId) ? Results.Unauthorized() : UpdateResult(await tickets.AssignAsync(key, actorId, request, token)))
            .AddEndpointFilter<CsrfValidationFilter>().WithSummary("Назначить активного Admin или снять назначение: assignedToId/null и ожидаемая version")
            .Produces<TicketResponse>().ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(409);
        endpoints.MapPost("/api/tickets", async (CreateTicketRequest request, ClaimsPrincipal user,
            ITicketService tickets, CancellationToken token) =>
        {
            if (!Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var authorId) || authorId == Guid.Empty)
                return Results.Unauthorized();
            var result = await tickets.CreateAsync(authorId, request, token);
            return result.Error switch
            {
                TicketOperationError.Validation => Results.ValidationProblem(result.Errors!),
                TicketOperationError.Conflict => Results.Problem(statusCode: 409,
                    title: "Кабинет, оборудование или автор заявки больше недоступны. Проверьте выбранные данные."),
                _ => Results.Json(result.Value, statusCode: 201)
            };
        }).RequireAuthorization(AuthorizationPolicies.Teacher).AddEndpointFilter<CsrfValidationFilter>()
            .WithSummary("Создать IT-заявку от текущего преподавателя")
            .WithDescription("Категория: PrintersScanners, Computers, NetworkInternet, Software, ProjectorsInteractiveBoards, Accounts, Other. Кабинет и оборудование необязательны. Номер, автор, статус New и приоритет Normal назначаются сервером.")
            .Produces<TicketCreatedResponse>(201).ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403).ProducesProblem(409);
    }

    private static bool UserId(ClaimsPrincipal user, out Guid id) => Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out id) && id != Guid.Empty;
    private static bool ValidId(string id, out Guid key) => Guid.TryParse(id, out key) && key != Guid.Empty;
    private static IResult InvalidId() => Results.ValidationProblem(new Dictionary<string, string[]> { ["Id"] = ["Укажите непустой UUID."] });
    private static IResult UpdateResult(TicketUpdateResult result) => result.Error switch
    {
        TicketOperationError.Validation => Results.ValidationProblem(result.Errors!),
        TicketOperationError.NotFound => Results.Problem(statusCode: 404, title: "Заявка не найдена."),
        TicketOperationError.InvalidAssignee => Results.Problem(statusCode: 409, title: "Исполнитель больше недоступен. Выберите активного IT-администратора.",
            extensions: new Dictionary<string, object?> { ["code"] = "ticket_assignee_conflict" }),
        TicketOperationError.Conflict => Results.Problem(statusCode: 409, title: "Заявка уже была изменена. Обновите данные перед сохранением.",
            extensions: new Dictionary<string, object?> { ["code"] = "ticket_version_conflict" }),
        _ => Results.Ok(result.Value)
    };
}
