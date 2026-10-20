using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SchoolCRM.Application.Authentication;
using SchoolCRM.Infrastructure.Persistence;

namespace SchoolCRM.Infrastructure.Identity;

public sealed class IdentityInitializer(
    AppDbContext dbContext,
    RoleManager<IdentityRole<Guid>> roleManager,
    UserManager<ApplicationUser> userManager)
{
    // The same transaction-scoped lock serializes role and bootstrap-admin initialization.
    private const long InitializationLock = 6734799937102101;

    public async Task InitializeRolesAsync(CancellationToken cancellationToken = default)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        await AcquireInitializationLockAsync(cancellationToken);
        await EnsureRolesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<bool> InitializeAdminAsync(
        string userName,
        string displayName,
        string password,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userName) || userName.Length > 256 || userName != userName.Trim())
        {
            throw new ArgumentException("Логин обязателен, не должен содержать внешние пробелы и превышать 256 символов.", nameof(userName));
        }

        if (string.IsNullOrWhiteSpace(displayName) || displayName.Length > 200 || displayName.Any(char.IsControl))
        {
            throw new ArgumentException("Имя сотрудника обязательно, не должно содержать управляющие символы и превышать 200 символов.", nameof(displayName));
        }

        if (string.IsNullOrEmpty(password) || password.Length > 128)
        {
            throw new ArgumentException("Пароль обязателен и не должен превышать 128 символов.", nameof(password));
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        await AcquireInitializationLockAsync(cancellationToken);
        await EnsureRolesAsync(cancellationToken);

        var normalizedName = userManager.NormalizeName(userName);
        var existingUser = await dbContext.Users.AsNoTracking()
            .SingleOrDefaultAsync(user => user.NormalizedUserName == normalizedName, cancellationToken);

        if (existingUser is not null)
        {
            var isAdmin = await dbContext.UserRoles.AsNoTracking()
                .Join(dbContext.Roles, membership => membership.RoleId, role => role.Id,
                    (membership, role) => new { membership.UserId, role.Name })
                .AnyAsync(membership => membership.UserId == existingUser.Id && membership.Name == AppRoles.Admin,
                    cancellationToken);

            if (!isAdmin || existingUser.DisplayName != displayName)
            {
                throw new InvalidOperationException("Логин уже занят. Первоначальная инициализация не изменяет существующие учётные записи.");
            }

            await transaction.CommitAsync(cancellationToken);
            return false;
        }

        var adminExists = await dbContext.UserRoles.AsNoTracking()
            .Join(dbContext.Roles, membership => membership.RoleId, role => role.Id,
                (membership, role) => role.Name)
            .AnyAsync(roleName => roleName == AppRoles.Admin, cancellationToken);

        if (adminExists)
        {
            throw new InvalidOperationException("Первоначальный администратор уже существует. Повторное создание запрещено.");
        }

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = userName,
            DisplayName = displayName,
            LockoutEnabled = true
        };

        cancellationToken.ThrowIfCancellationRequested();
        EnsureSucceeded(await userManager.CreateAsync(user, password));
        cancellationToken.ThrowIfCancellationRequested();
        EnsureSucceeded(await userManager.AddToRoleAsync(user, AppRoles.Admin));
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    private async Task AcquireInitializationLockAsync(CancellationToken cancellationToken)
    {
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock({InitializationLock})", cancellationToken);
    }

    private async Task EnsureRolesAsync(CancellationToken cancellationToken)
    {
        foreach (var roleName in new[] { AppRoles.Admin, AppRoles.Manager, AppRoles.Teacher })
        {
            var normalizedName = roleManager.NormalizeKey(roleName);
            if (await dbContext.Roles.AsNoTracking().AnyAsync(role => role.NormalizedName == normalizedName, cancellationToken))
            {
                continue;
            }

            cancellationToken.ThrowIfCancellationRequested();
            EnsureSucceeded(await roleManager.CreateAsync(new IdentityRole<Guid>(roleName) { Id = Guid.NewGuid() }));
        }
    }

    private static void EnsureSucceeded(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            // Identity descriptions can include account identifiers; only stable error codes are reported.
            throw new InvalidOperationException($"Не удалось выполнить инициализацию Identity: {string.Join(", ", result.Errors.Select(error => error.Code))}.");
        }
    }
}
