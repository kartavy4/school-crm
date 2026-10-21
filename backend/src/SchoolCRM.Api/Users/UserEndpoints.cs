using SchoolCRM.Api.Authentication;
using SchoolCRM.Application.Users;

namespace SchoolCRM.Api.Users;

public static class UserEndpoints
{
    public static void MapUserEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/users").WithTags("Users").RequireAuthorization(AuthorizationPolicies.Admin);
        group.MapGet("/", async ([AsParameters] UserListQuery query, IUserManagementService users, CancellationToken token) =>
        {
            var errors = query.Validate();
            return errors.Count != 0 ? Results.ValidationProblem(errors) : Results.Ok(await users.ListAsync(query, token));
        }).WithSummary("Найти пользователей; сортировка по нормализованному логину и id")
            .Produces<UserPage>().ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403);

        group.MapGet("/{id}", async (string id, IUserManagementService users, CancellationToken token) =>
        {
            if (!ValidId(id, out var key)) return InvalidId();
            var user = await users.GetAsync(key, token);
            return user is null ? Results.Problem(statusCode: 404, title: "Пользователь не найден.") : Results.Ok(user);
        }).WithSummary("Получить публичные данные учётной записи")
            .Produces<UserResponse>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);

        group.MapPost("/", async (CreateUserRequest request, IUserManagementService users, CancellationToken token)
            => ToHttp(await users.CreateAsync(request, token), created: true))
            .AddEndpointFilter<CsrfValidationFilter>().WithSummary("Создать сотрудника и однократно выдать временный пароль")
            .Produces<TemporaryPasswordResponse>(201).ProducesValidationProblem().ProducesProblem(400)
            .ProducesProblem(401).ProducesProblem(403).ProducesProblem(409);

        group.MapPut("/{id}", async (string id, UpdateUserRequest request, IUserManagementService users, CancellationToken token)
            => !ValidId(id, out var key) ? InvalidId() : ToHttp(await users.UpdateAsync(key, request, token)))
            .AddEndpointFilter<CsrfValidationFilter>().WithSummary("Изменить логин и отображаемое имя")
            .Produces<UserResponse>().ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403)
            .ProducesProblem(404).ProducesProblem(409);

        group.MapPut("/{id}/roles", async (string id, UpdateUserRolesRequest request, IUserManagementService users, CancellationToken token)
            => !ValidId(id, out var key) ? InvalidId() : ToHttp(await users.SetRolesAsync(key, request, token)))
            .AddEndpointFilter<CsrfValidationFilter>().WithSummary("Установить роли Teacher/Manager; Admin защищён")
            .Produces<UserResponse>().ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403)
            .ProducesProblem(404).ProducesProblem(409);

        foreach (var active in new[] { false, true })
        {
            group.MapPost(active ? "/{id}/enable" : "/{id}/disable",
                async (string id, IUserManagementService users, CancellationToken token)
                    => !ValidId(id, out var key) ? InvalidId() : ToHttp(await users.SetActiveAsync(key, active, token)))
                .AddEndpointFilter<CsrfValidationFilter>().WithSummary(active ? "Включить учётную запись" : "Отключить учётную запись")
                .Produces<UserResponse>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403)
                .ProducesProblem(404).ProducesProblem(409);
        }

        group.MapPost("/{id}/reset-password", async (string id, IUserManagementService users, CancellationToken token)
            => !ValidId(id, out var key) ? InvalidId() : ToHttp(await users.ResetPasswordAsync(key, token)))
            .AddEndpointFilter<CsrfValidationFilter>().WithSummary("Сбросить пароль, отозвать сессии и однократно выдать временный пароль")
            .Produces<TemporaryPasswordResponse>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403)
            .ProducesProblem(404).ProducesProblem(409);
    }

    internal static IResult ToHttp<T>(UserOperationResult<T> result, bool created = false)
    {
        return result.Error switch
        {
            UserOperationError.Validation => Results.ValidationProblem(result.Errors!),
            UserOperationError.NotFound => Results.Problem(statusCode: 404, title: "Пользователь не найден."),
            UserOperationError.Forbidden => Results.Problem(statusCode: 403, title: "Изменение учётной записи Admin через API запрещено."),
            UserOperationError.Conflict => Results.Problem(statusCode: 409, title: "Логин занят, состояние недопустимо или запись изменена. Обновите данные."),
            UserOperationError.Unauthorized => Results.Problem(statusCode: 401, title: "Не удалось сменить пароль. Проверьте текущий пароль или войдите снова."),
            _ when created && result.Value is TemporaryPasswordResponse response => Results.Created($"/api/users/{response.User.Id}", response),
            _ => Results.Ok(result.Value)
        };
    }

    private static bool ValidId(string id, out Guid key) => Guid.TryParse(id, out key) && key != Guid.Empty;
    private static IResult InvalidId() => Results.ValidationProblem(new Dictionary<string, string[]>
        { ["Id"] = ["Укажите непустой идентификатор UUID."] });
}
