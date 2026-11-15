using System.Security.Claims;
using SchoolCRM.Api.Authentication;
using SchoolCRM.Application.Dashboard;

namespace SchoolCRM.Api.Dashboard;

public static class DashboardEndpoints
{
    public static void MapDashboardEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var admin = endpoints.MapGroup("/api/dashboard/admin").WithTags("Dashboard")
            .RequireAuthorization(AuthorizationPolicies.Admin);
        admin.MapGet("/", async (ClaimsPrincipal user, IDashboardService dashboard, CancellationToken token) =>
        {
            if (!UserId(user, out var adminId)) return Results.Unauthorized();
            return Results.Ok(await dashboard.AdminAsync(adminId, token));
        }).WithSummary("Панель администратора: заявки школы и назначенные текущему администратору поручения")
            .Produces<AdminDashboard>().ProducesProblem(401).ProducesProblem(403);
        admin.MapGet("/work", async ([AsParameters] DashboardWorkQuery query, ClaimsPrincipal user,
            IDashboardService dashboard, CancellationToken token) =>
        {
            if (!UserId(user, out var adminId)) return Results.Unauthorized();
            var errors = query.Validate();
            return errors.Count != 0 ? Results.ValidationProblem(errors)
                : Results.Ok(await dashboard.AdminWorkAsync(adminId, query, token));
        }).WithSummary("Единый список назначенной работы: активные заявки и поручения по приоритету и сроку")
            .Produces<UnifiedWorkPage>().ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403);
        admin.MapGet("/history", async ([AsParameters] DashboardHistoryQuery query, ClaimsPrincipal user,
            IDashboardService dashboard, CancellationToken token) =>
        {
            if (!UserId(user, out var adminId)) return Results.Unauthorized();
            var errors = query.Validate();
            return errors.Count != 0 ? Results.ValidationProblem(errors)
                : Results.Ok(await dashboard.AdminHistoryAsync(adminId, query, token));
        }).WithSummary("История значимых действий: события всех заявок и назначенных текущему администратору поручений")
            .Produces<AuditHistoryPage>().ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403);

        var manager = endpoints.MapGroup("/api/dashboard/manager").WithTags("Dashboard")
            .RequireAuthorization(AuthorizationPolicies.Manager);
        manager.MapGet("/", async (ClaimsPrincipal user, IDashboardService dashboard, CancellationToken token) =>
        {
            if (!UserId(user, out var managerId)) return Results.Unauthorized();
            return Results.Ok(await dashboard.ManagerAsync(managerId, token));
        }).WithSummary("Панель руководителя: только собственные поручения")
            .Produces<ManagerDashboard>().ProducesProblem(401).ProducesProblem(403);

        var teacher = endpoints.MapGroup("/api/dashboard/teacher").WithTags("Dashboard")
            .RequireAuthorization(AuthorizationPolicies.Teacher);
        teacher.MapGet("/", async (ClaimsPrincipal user, IDashboardService dashboard, CancellationToken token) =>
        {
            if (!UserId(user, out var teacherId)) return Results.Unauthorized();
            return Results.Ok(await dashboard.TeacherAsync(teacherId, token));
        }).WithSummary("Панель преподавателя: только собственные заявки")
            .Produces<TeacherDashboard>().ProducesProblem(401).ProducesProblem(403);
    }

    private static bool UserId(ClaimsPrincipal user, out Guid id)
        => Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out id) && id != Guid.Empty;
}
