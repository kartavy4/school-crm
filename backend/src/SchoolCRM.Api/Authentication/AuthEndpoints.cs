using Microsoft.AspNetCore.Antiforgery;
using SchoolCRM.Application.Authentication;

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
    }
}

public sealed record CsrfTokenResponse(string RequestToken, string HeaderName);
