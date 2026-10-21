using Microsoft.AspNetCore.Antiforgery;
using SchoolCRM.Application.Authentication;
using Microsoft.AspNetCore.Identity;
using SchoolCRM.Application.Users;
using SchoolCRM.Api.Users;
using SchoolCRM.Infrastructure.Identity;

namespace SchoolCRM.Api.Authentication;

public static class AuthEndpoints
{
    public static void MapAuthenticationEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/auth").WithTags("Authentication");
        group.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            return await next(context);
        });

        group.MapGet("/csrf", (HttpContext context, IAntiforgery antiforgery) =>
        {
            var tokens = antiforgery.GetAndStoreTokens(context);
            return Results.Ok(new CsrfTokenResponse(tokens.RequestToken!, tokens.HeaderName!));
        }).AllowAnonymous().WithSummary("Получить CSRF-токен для текущей сессии")
            .Produces<CsrfTokenResponse>();

        group.MapPost("/login", async (LoginRequest request, AuthSessionService sessions, CancellationToken token) =>
        {
            var errors = request.Validate();
            if (errors.Count != 0) return Results.ValidationProblem(errors);
            var user = await sessions.LoginAsync(request, token);
            return user is null
                ? Results.Problem(statusCode: StatusCodes.Status401Unauthorized,
                    title: "Не удалось войти. Проверьте имя пользователя и пароль.")
                : Results.Ok(user);
        }).AllowAnonymous().RequireRateLimiting("auth-login").AddEndpointFilter<CsrfValidationFilter>()
            .WithSummary("Войти по имени пользователя и паролю")
            .Produces<CurrentUserResponse>().ProducesValidationProblem().ProducesProblem(400)
            .ProducesProblem(401).ProducesProblem(429);

        group.MapPost("/logout", async (AuthSessionService sessions) =>
        {
            await sessions.LogoutAsync();
            return Results.NoContent();
        }).RequireAuthorization().AddEndpointFilter<CsrfValidationFilter>()
            .WithSummary("Выйти из текущего браузера")
            .Produces(204).ProducesProblem(400).ProducesProblem(401);

        group.MapGet("/me", async (HttpContext context, AuthSessionService sessions, CancellationToken token) =>
        {
            var user = await sessions.GetCurrentAsync(context.User, token);
            return user is null ? Results.Problem(statusCode: 401, title: "Требуется вход.") : Results.Ok(user);
        }).RequireAuthorization().WithSummary("Получить текущего пользователя и его роли")
            .Produces<CurrentUserResponse>().ProducesProblem(401);

        group.MapPost("/change-password", async (ChangePasswordRequest request, HttpContext context,
            UserManager<ApplicationUser> identity, IUserManagementService users, AuthSessionService sessions, CancellationToken token) =>
        {
            var id = identity.GetUserId(context.User);
            var stamp = context.User.FindFirst(identity.Options.ClaimsIdentity.SecurityStampClaimType)?.Value;
            if (!Guid.TryParse(id, out var key) || stamp is null) return Results.Problem(statusCode: 401, title: "Требуется вход.");
            var result = await users.ChangeRequiredPasswordAsync(key, stamp, request, token);
            if (result.Error is not null) return UserEndpoints.ToHttp(result);
            await sessions.LogoutAsync();
            return Results.NoContent();
        }).RequireAuthorization().RequireRateLimiting("auth-login").AddEndpointFilter<CsrfValidationFilter>()
            .WithSummary("Обязательно сменить временный пароль; затем требуется новый вход")
            .Produces(204).ProducesValidationProblem().ProducesProblem(400).ProducesProblem(401)
            .ProducesProblem(409).ProducesProblem(429);
    }
}

public sealed record CsrfTokenResponse(string RequestToken, string HeaderName);
