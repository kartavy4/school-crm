using Microsoft.AspNetCore.Antiforgery;

namespace SchoolCRM.Api.Authentication;

public sealed class CsrfValidationFilter(IAntiforgery antiforgery) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        try
        {
            await antiforgery.ValidateRequestAsync(context.HttpContext);
        }
        catch (AntiforgeryValidationException)
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest,
                title: "Недействительный CSRF-токен. Обновите токен и повторите запрос.");
        }

        return await next(context);
    }
}
