using System.Security.Claims;
using SchoolCRM.Api.Authentication;
using SchoolCRM.Application.Equipment;

namespace SchoolCRM.Api.Equipment;

public static class MaintenanceEndpoints
{
    public static void MapMaintenanceEndpoints(this RouteGroupBuilder equipment)
    {
        var group = equipment.MapGroup("/{equipmentId}/maintenance");
        group.MapGet("/", async (string equipmentId, [AsParameters] MaintenanceRecordListQuery query,
            IMaintenanceService maintenance, CancellationToken token) =>
        {
            if (!ValidId(equipmentId, out var id)) return InvalidId();
            var errors = query.Validate();
            if (errors.Count != 0) return Results.ValidationProblem(errors);
            var page = await maintenance.ListAsync(id, query, token);
            return page is null ? NotFound() : Results.Ok(page);
        }).WithSummary("Получить историю обслуживания оборудования")
            .WithDescription("Серверная пагинация: page=1, pageSize=20 (1–100). Порядок: performedOn desc, createdAt desc, id desc.")
            .Produces<MaintenanceRecordPage>().ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);

        group.MapPost("/", async (string equipmentId, CreateMaintenanceRecordRequest request, ClaimsPrincipal user,
            IMaintenanceService maintenance, CancellationToken token) =>
        {
            if (!ValidId(equipmentId, out var id)) return InvalidId();
            if (!ValidId(user.FindFirstValue(ClaimTypes.NameIdentifier), out var authorId)) return Results.Unauthorized();
            var result = await maintenance.CreateAsync(id, authorId, request, token);
            return result.Error switch
            {
                MaintenanceOperationError.Validation => Results.ValidationProblem(result.Errors!),
                MaintenanceOperationError.NotFound => NotFound(),
                MaintenanceOperationError.Conflict => Results.Problem(statusCode: 409, title: "Оборудование или автор записи больше недоступны. Обновите сведения."),
                _ => Results.Json(result.Value, statusCode: 201)
            };
        }).RequireAuthorization(AuthorizationPolicies.Admin).AddEndpointFilter<CsrfValidationFilter>()
            .WithSummary("Добавить неизменяемую запись обслуживания")
            .Produces<MaintenanceRecordResponse>(201).ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403)
            .ProducesProblem(404).ProducesProblem(409);
    }

    private static bool ValidId(string? value, out Guid id) => Guid.TryParse(value, out id) && id != Guid.Empty;
    private static IResult InvalidId() => Results.ValidationProblem(new Dictionary<string, string[]>
        { ["EquipmentId"] = ["Укажите непустой идентификатор оборудования UUID."] });
    private static IResult NotFound() => Results.Problem(statusCode: 404, title: "Оборудование не найдено.");
}
