using System.Globalization;
using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using SchoolCRM.Application.Authentication;

namespace SchoolCRM.Api.Authentication;

public static class AuthenticationConfiguration
{
    public static IServiceCollection AddSchoolCrmAuthentication(
        this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        var securePolicy = environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
        services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = IdentityConstants.ApplicationScheme;
            options.DefaultChallengeScheme = IdentityConstants.ApplicationScheme;
            options.DefaultSignInScheme = IdentityConstants.ApplicationScheme;
        }).AddIdentityCookies();

        services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.Name = "SchoolCRM.Auth";
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = securePolicy;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.Path = "/";
            options.ExpireTimeSpan = TimeSpan.FromHours(8);
            options.SlidingExpiration = false;
            options.Events.OnValidatePrincipal = AccountCookieValidation.ValidateAsync;
            options.Events.OnRedirectToLogin = context => WriteAuthProblemAsync(context, 401, "Требуется вход.");
            options.Events.OnRedirectToAccessDenied = context => WriteAuthProblemAsync(context, 403, "Доступ запрещён.");
        });
        services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.FromMinutes(5));
        services.AddAntiforgery(options =>
        {
            options.HeaderName = "X-CSRF-TOKEN";
            options.Cookie.Name = "SchoolCRM.Csrf";
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = securePolicy;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.Path = "/";
        });
        services.AddAuthorization(options =>
        {
            options.AddPolicy(AuthorizationPolicies.WorkTaskReader, policy => policy.RequireAuthenticatedUser().RequireRole(AppRoles.Admin, AppRoles.Manager));
            options.AddPolicy(AuthorizationPolicies.TicketReader, policy => policy.RequireAuthenticatedUser().RequireRole(AppRoles.Admin, AppRoles.Teacher));
            options.AddPolicy(AuthorizationPolicies.Admin, policy => policy.RequireAuthenticatedUser().RequireRole(AppRoles.Admin));
            options.AddPolicy(AuthorizationPolicies.Manager, policy => policy.RequireAuthenticatedUser().RequireRole(AppRoles.Manager));
            options.AddPolicy(AuthorizationPolicies.Teacher, policy => policy.RequireAuthenticatedUser().RequireRole(AppRoles.Teacher));
        });
        services.AddRateLimiter(options =>
        {
            options.AddPolicy("auth-login", context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 20,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                    AutoReplenishment = true
                }));
            options.OnRejected = async (context, token) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                    context.HttpContext.Response.Headers.RetryAfter = Math.Ceiling(retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                await Results.Problem(statusCode: 429, title: "Слишком много попыток входа. Повторите позже.")
                    .ExecuteAsync(context.HttpContext);
            };
        });
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.ForwardLimit = 1;
            options.KnownProxies.Clear();
            options.KnownIPNetworks.Clear();
            // Trust only explicitly configured reverse proxy addresses. Never trust a client-supplied header by default.
            foreach (var value in configuration.GetSection("ReverseProxy:KnownProxies").Get<string[]>() ?? [])
            {
                if (!IPAddress.TryParse(value, out var address))
                    throw new InvalidOperationException("Некорректный адрес доверенного reverse proxy.");
                options.KnownProxies.Add(address);
            }
            // Empty KnownProxies/Networks means trust all in ASP.NET Core; use an unreachable sentinel instead.
            if (options.KnownProxies.Count == 0) options.KnownProxies.Add(IPAddress.None);
        });
        services.AddScoped<AuthSessionService>();
        services.AddSingleton<DummyPasswordVerifier>();
        return services;
    }

    private static Task WriteAuthProblemAsync(RedirectContext<CookieAuthenticationOptions> context, int status, string title)
    {
        context.Response.Headers.CacheControl = "no-store";
        return Results.Problem(statusCode: status, title: title).ExecuteAsync(context.HttpContext);
    }
}
