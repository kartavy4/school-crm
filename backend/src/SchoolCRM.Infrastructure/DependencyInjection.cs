using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SchoolCRM.Infrastructure.Identity;
using SchoolCRM.Infrastructure.Persistence;
using SchoolCRM.Application.Users;
using SchoolCRM.Infrastructure.Users;
using SchoolCRM.Application.Classrooms;
using SchoolCRM.Infrastructure.Classrooms;

namespace SchoolCRM.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));
        services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.Password.RequiredLength = 12;
                options.Password.RequiredUniqueChars = 4;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = true;
                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddSignInManager()
            .AddDefaultTokenProviders()
            .AddEntityFrameworkStores<AppDbContext>();
        services.AddScoped<IdentityInitializer>();
        services.AddScoped<IUserManagementService, UserManagementService>();
        services.AddScoped<IClassroomService, ClassroomService>();
        services.AddScoped<Application.Equipment.IEquipmentService, Equipment.EquipmentService>();
        services.AddScoped<Application.Equipment.IMaintenanceService, Equipment.MaintenanceService>();
        services.AddScoped<Application.Tickets.ITicketService, Tickets.TicketService>();
        services.AddScoped<Application.Tickets.ITicketAttachmentService, Tickets.TicketAttachmentService>();
        services.AddScoped<Application.Tasks.IWorkTaskService, Tasks.WorkTaskService>();
        services.AddScoped<Application.Dashboard.IDashboardService, Dashboard.DashboardService>();
        return services;
    }
}
