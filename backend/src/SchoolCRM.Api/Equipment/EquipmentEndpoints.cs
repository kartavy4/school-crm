using SchoolCRM.Api.Authentication;
using SchoolCRM.Application.Equipment;

namespace SchoolCRM.Api.Equipment;

public static class EquipmentEndpoints
{
    public static void MapEquipmentEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/equipment").WithTags("Equipment").RequireAuthorization();
        group.MapMaintenanceEndpoints();
        group.MapGet("/", async ([AsParameters] EquipmentListQuery query, IEquipmentService equipment, CancellationToken token) =>
        {
            var errors = query.Validate();
            return errors.Count != 0 ? Results.ValidationProblem(errors) : Results.Ok(await equipment.ListAsync(query, token));
        }).WithSummary("Получить оборудование: поиск, тип, статус, кабинет, сортировка и страницы")
            .WithDescription("search: название/производитель/модель/IP/серийный/инвентарный номер, до 200 символов. " +
                "type/status: канонические имена enum. classroomId: непустой UUID; withoutClassroom: true/false, " +
                "true несовместим с classroomId. sortBy: createdAt/name/manufacturer/model/type/status/classroomNumber/inventoryNumber; " +
                "sortDirection: asc/desc. По умолчанию createdAt asc, id asc; NULL всегда в конце, дополнительный ключ id asc.")
            .Produces<EquipmentPage>().ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403);

        group.MapGet("/{id}", async (string id, IEquipmentService equipment, CancellationToken token) =>
        {
            if (!ValidId(id, out var key)) return InvalidId();
            var value = await equipment.GetAsync(key, token);
            return value is null ? Results.Problem(statusCode: 404, title: "Оборудование не найдено.") : Results.Ok(value);
        }).WithSummary("Получить сведения об оборудовании")
            .Produces<EquipmentResponse>().ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);

        group.MapPost("/", async (EquipmentRequest request, IEquipmentService equipment, CancellationToken token)
            => ToHttp(await equipment.CreateAsync(request, token), created: true))
            .RequireAuthorization(AuthorizationPolicies.Admin).AddEndpointFilter<CsrfValidationFilter>()
            .WithSummary("Создать оборудование")
            .Produces<EquipmentResponse>(201).ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403).ProducesProblem(409);

        group.MapPut("/{id}", async (string id, EquipmentRequest request, IEquipmentService equipment, CancellationToken token)
            => !ValidId(id, out var key) ? InvalidId() : ToHttp(await equipment.UpdateAsync(key, request, token)))
            .RequireAuthorization(AuthorizationPolicies.Admin).AddEndpointFilter<CsrfValidationFilter>()
            .WithSummary("Изменить оборудование")
            .Produces<EquipmentResponse>().ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403)
            .ProducesProblem(404).ProducesProblem(409);
        group.MapDelete("/{id}", async (string id, IEquipmentService equipment, CancellationToken token) =>
        {
            if (!ValidId(id, out var key)) return InvalidId();
            var result = await equipment.DeleteAsync(key, token);
            return result.Error is null ? Results.NoContent() : ToHttp(result);
        }).RequireAuthorization(AuthorizationPolicies.Admin).AddEndpointFilter<CsrfValidationFilter>()
            .WithSummary("Удалить ошибочно добавленное оборудование")
            .Produces(204).ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(409);
    }

    private static IResult ToHttp(EquipmentOperationResult result, bool created = false) => result.Error switch
    {
        EquipmentOperationError.Validation => Results.ValidationProblem(result.Errors!),
        EquipmentOperationError.NotFound => Results.Problem(statusCode: 404, title: "Оборудование не найдено."),
        EquipmentOperationError.MaintenanceHistory => Results.Problem(statusCode: 409,
            title: "Нельзя удалить оборудование с историей обслуживания. Для списания установите статус “Выведено из эксплуатации”.",
            extensions: new Dictionary<string, object?> { ["code"] = "equipment_maintenance_exists" }),
        EquipmentOperationError.Conflict => Results.Problem(statusCode: 409, title: "Операция конфликтует с текущим состоянием или связанными данными. Обновите сведения."),
        _ when created => Results.Created($"/api/equipment/{result.Value!.Id}", result.Value),
        _ => Results.Ok(result.Value)
    };

    private static bool ValidId(string id, out Guid key) => Guid.TryParse(id, out key) && key != Guid.Empty;
    private static IResult InvalidId() => Results.ValidationProblem(new Dictionary<string, string[]>
        { ["Id"] = ["Укажите непустой идентификатор UUID."] });
}
