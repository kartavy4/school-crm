using System.Security.Claims;
using SchoolCRM.Api.Authentication;
using SchoolCRM.Application.Tickets;

namespace SchoolCRM.Api.Tickets;

public static class TicketEndpoints
{
    public static void MapTicketEndpoints(this IEndpointRouteBuilder endpoints)
    {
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
}
