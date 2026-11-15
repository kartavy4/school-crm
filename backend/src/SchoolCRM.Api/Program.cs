using SchoolCRM.Api;
using SchoolCRM.Api.Authentication;
using SchoolCRM.Api.Users;
using SchoolCRM.Api.Classrooms;
using SchoolCRM.Api.Equipment;
using SchoolCRM.Api.Tickets;
using SchoolCRM.Api.Tasks;
using SchoolCRM.Api.Dashboard;
using SchoolCRM.Infrastructure;
using SchoolCRM.Infrastructure.Persistence;
using Serilog;

var builder = WebApplication.CreateBuilder(args.Where(arg => arg is not "--migrate-database" and not "--initialize-auth").ToArray());

builder.Services.AddSerilog(configuration => configuration.ReadFrom.Configuration(builder.Configuration));
builder.Services.AddProblemDetails();
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddOpenApi();

var connectionString = builder.Configuration.GetConnectionString("SchoolCrm");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException("Настройте ConnectionStrings__SchoolCrm через переменные окружения.");
}

builder.Services.AddInfrastructure(connectionString);
builder.Services.AddSingleton(TimeProvider.System);
var schoolTimeZone = TimeZoneInfo.FindSystemTimeZoneById(builder.Configuration["SchoolTimeZone"]
    ?? throw new InvalidOperationException("Настройте SchoolTimeZone."));
builder.Services.AddSingleton(provider => new SchoolCRM.Application.Tasks.SchoolCalendar(
    provider.GetRequiredService<TimeProvider>(), schoolTimeZone));
builder.Services.AddSchoolCrmDataProtection(builder.Configuration, builder.Environment);
builder.Services.AddSchoolCrmAuthentication(builder.Configuration, builder.Environment);
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>("postgresql", tags: ["ready"]);

var app = builder.Build();
if (await IdentityCommands.TryExecuteAsync(app, args)) return;

// Fail closed when a hosting transport cannot identify the direct peer.
app.UseWhen(context => context.Connection.RemoteIpAddress is not null,
    branch => branch.UseForwardedHeaders());
app.UseSerilogRequestLogging();
app.UseExceptionHandler();
app.UseStatusCodePages(context => Results.Problem(statusCode: context.HttpContext.Response.StatusCode)
    .ExecuteAsync(context.HttpContext));

app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api/auth") || context.Request.Path.StartsWithSegments("/api/users") ||
        context.Request.Path.StartsWithSegments("/api/classrooms") || context.Request.Path.StartsWithSegments("/api/equipment") ||
        context.Request.Path.StartsWithSegments("/api/tickets") || context.Request.Path.StartsWithSegments("/api/work-tasks") ||
        context.Request.Path.StartsWithSegments("/api/dashboard"))
    {
        context.Response.Headers.CacheControl = "no-store";
        if (!app.Environment.IsDevelopment() && !context.Request.IsHttps)
        {
            await Results.Problem(statusCode: 400, title: "Для аутентификации требуется HTTPS.").ExecuteAsync(context);
            return;
        }
    }
    await next(context);
});
app.UseAuthentication();
app.Use(async (context, next) =>
{
    if (context.User.Identity?.IsAuthenticated == true &&
        context.Items[AccountCookieValidation.PasswordChangeRequired] is true &&
        context.Request.Path.StartsWithSegments("/api") &&
        !new[] { "/api/auth/csrf", "/api/auth/me", "/api/auth/logout", "/api/auth/change-password" }
            .Contains(context.Request.Path.Value?.TrimEnd('/'), StringComparer.OrdinalIgnoreCase))
    {
        context.Response.Headers.CacheControl = "no-store";
        await Results.Problem(statusCode: 403, title: "Необходимо сменить временный пароль.",
            extensions: new Dictionary<string, object?> { ["code"] = "password_change_required" }).ExecuteAsync(context);
        return;
    }
    await next(context);
});
app.UseAuthorization();
app.UseRateLimiter();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi("/api/openapi/{documentName}.json");
}

app.MapFoundationHealthChecks();
app.MapAuthenticationEndpoints();
app.MapUserEndpoints();
app.MapClassroomEndpoints();
app.MapEquipmentEndpoints();
app.MapTicketEndpoints();
app.MapWorkTaskEndpoints();
app.MapWorkTaskActivityEndpoints();
app.MapDashboardEndpoints();
app.Run();

public partial class Program;
