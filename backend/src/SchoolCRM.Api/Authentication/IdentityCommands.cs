using Microsoft.EntityFrameworkCore;
using SchoolCRM.Infrastructure.Identity;
using SchoolCRM.Infrastructure.Persistence;

namespace SchoolCRM.Api.Authentication;

public static class IdentityCommands
{
    // Explicit administrative commands never run during normal web startup.
    public static async Task<bool> TryExecuteAsync(WebApplication app, string[] args)
    {
        var migrate = args.Contains("--migrate-database", StringComparer.Ordinal);
        var initialize = args.Contains("--initialize-auth", StringComparer.Ordinal);
        if (!migrate && !initialize) return false;
        if (migrate && initialize)
            throw new InvalidOperationException("Запускайте миграцию и инициализацию отдельными командами.");

        await using var scope = app.Services.CreateAsyncScope();
        var token = app.Lifetime.ApplicationStopping;
        if (migrate)
        {
            var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            try
            {
                // The advisory lock keeps two operators or two containers from applying the same migration twice.
                await DatabaseMigrationLock.MigrateAsync(database, token, app.Logger);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception)
            {
                // Safe operator error: the exception type only, without connection details, secrets or stack traces.
                app.Logger.LogError("Database migration failed ({ExceptionType}). Already applied migrations stay applied. Resolve the cause and repeat the command.",
                    exception.GetType().Name);
                Environment.ExitCode = 1;
                return true;
            }
            app.Logger.LogInformation("Database migrations applied by explicit command");
            return true;
        }

        var initializer = scope.ServiceProvider.GetRequiredService<IdentityInitializer>();
        var userName = app.Configuration["BootstrapAdmin:UserName"];
        var displayName = app.Configuration["BootstrapAdmin:DisplayName"];
        var passwordFile = app.Configuration["BootstrapAdmin:PasswordFile"];
        if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrWhiteSpace(displayName) || string.IsNullOrWhiteSpace(passwordFile))
            throw new InvalidOperationException("Для инициализации задайте BootstrapAdmin__UserName, DisplayName и PasswordFile.");

        // Keep the owner-supplied password out of command arguments and environment variable values.
        var password = (await File.ReadAllTextAsync(passwordFile, token)).TrimEnd('\r', '\n');
        await initializer.InitializeAdminAsync(userName, displayName, password, token);
        app.Logger.LogInformation("Identity roles and initial administrator initialized by explicit command");
        return true;
    }
}
