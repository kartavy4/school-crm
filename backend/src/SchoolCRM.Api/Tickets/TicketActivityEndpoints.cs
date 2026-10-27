using System.Security.Claims;
using SchoolCRM.Api.Authentication;
using SchoolCRM.Application.Tickets;

namespace SchoolCRM.Api.Tickets;

public static partial class TicketEndpoints
{
    private static void MapTicketActivityEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/tickets/{id}").WithTags("Tickets").RequireAuthorization(AuthorizationPolicies.TicketReader);
        group.MapGet("/comments", async (string id, [AsParameters] TicketActivityQuery query, ClaimsPrincipal user, ITicketService tickets, CancellationToken token) =>
        {
            if (!ValidId(id, out var key)) return InvalidId();
            if (!UserId(user, out var userId)) return Results.Unauthorized();
            var errors = query.Validate();
            if (errors.Count != 0) return Results.ValidationProblem(errors);
            var page = await tickets.CommentsAsync(key, userId, user.IsInRole(AuthorizationPolicies.Admin), query, token);
            return page is null ? MissingTicket() : Results.Ok(page);
        }).WithSummary("Комментарии разрешённой заявки: новые первыми, серверная пагинация")
            .Produces<TicketCommentPage>().ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);
        group.MapPost("/comments", async (string id, CreateTicketCommentRequest request, ClaimsPrincipal user, ITicketService tickets, CancellationToken token) =>
        {
            if (!ValidId(id, out var key)) return InvalidId();
            if (!UserId(user, out var userId)) return Results.Unauthorized();
            var result = await tickets.AddCommentAsync(key, userId, user.IsInRole(AuthorizationPolicies.Admin), request, token);
            return result.Error switch
            {
                TicketOperationError.NotFound => MissingTicket(),
                TicketOperationError.Validation => Results.ValidationProblem(result.Errors!),
                TicketOperationError.Conflict => Results.Problem(statusCode: 409, title: "Заявка или автор больше недоступны. Обновите комментарии перед повторной отправкой."),
                _ => Results.Json(result.Value, statusCode: 201)
            };
        }).AddEndpointFilter<CsrfValidationFilter>().WithSummary("Добавить комментарий от текущего сотрудника, включая закрытые заявки")
            .Produces<TicketCommentResponse>(201).ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(409);
        group.MapGet("/history", async (string id, [AsParameters] TicketActivityQuery query, ClaimsPrincipal user, ITicketService tickets, CancellationToken token) =>
        {
            if (!ValidId(id, out var key)) return InvalidId();
            if (!UserId(user, out var userId)) return Results.Unauthorized();
            var errors = query.Validate();
            if (errors.Count != 0) return Results.ValidationProblem(errors);
            var page = await tickets.HistoryAsync(key, userId, user.IsInRole(AuthorizationPolicies.Admin), query, token);
            return page is null ? MissingTicket() : Results.Ok(page);
        }).WithSummary("История разрешённой заявки: типизированные события с текущими именами участников")
            .Produces<TicketHistoryPage>().ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);
    }
    private static IResult MissingTicket() => Results.Problem(statusCode: 404, title: "Заявка не найдена.");
}
