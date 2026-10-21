using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SchoolCRM.Application.Authentication;
using SchoolCRM.Application.Users;
using SchoolCRM.Infrastructure.Identity;
using SchoolCRM.Infrastructure.Persistence;

namespace SchoolCRM.Infrastructure.Users;

public sealed class UserManagementService(AppDbContext db, UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signIn) : IUserManagementService
{
    public async Task<UserPage> ListAsync(UserListQuery query, CancellationToken token)
    {
        var source = db.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            var normalized = users.NormalizeName(search)!;
            var pattern = "%" + search.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
            source = source.Where(user => user.NormalizedUserName!.Contains(normalized) ||
                EF.Functions.ILike(user.DisplayName, pattern, "\\"));
        }
        if (query.IsActive is { } active) source = source.Where(user => user.IsActive == active);
        if (query.Role is { } roleName)
            source = source.Where(user => db.UserRoles.Join(db.Roles, link => link.RoleId, role => role.Id,
                (link, role) => new { link.UserId, role.Name }).Any(link => link.UserId == user.Id && link.Name == roleName));

        var total = await source.CountAsync(token);
        var items = await DescribeAsync(source.OrderBy(user => user.NormalizedUserName).ThenBy(user => user.Id)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize), token);
        return new(items, query.Page, query.PageSize, total);
    }

    public async Task<UserResponse?> GetAsync(Guid id, CancellationToken token)
        => (await DescribeAsync(db.Users.AsNoTracking().Where(user => user.Id == id), token)).SingleOrDefault();

    public async Task<UserOperationResult<TemporaryPasswordResponse>> CreateAsync(CreateUserRequest request, CancellationToken token)
    {
        var errors = request.Validate();
        if (errors.Count != 0) return UserOperationResult<TemporaryPasswordResponse>.Failure(UserOperationError.Validation, errors);
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        try
        {
            var password = GenerateTemporaryPassword();
            var user = new ApplicationUser
            {
                UserName = request.UserName!, DisplayName = request.DisplayName!.Trim(),
                MustChangePassword = true, LockoutEnabled = true
            };
            var result = await users.CreateAsync(user, password);
            if (!result.Succeeded) return IdentityFailure<TemporaryPasswordResponse>(result);
            token.ThrowIfCancellationRequested();
            result = await users.AddToRolesAsync(user, request.Roles!);
            if (!result.Succeeded) return IdentityFailure<TemporaryPasswordResponse>(result);
            var response = new TemporaryPasswordResponse((await GetAsync(user.Id, token))!, password);
            await transaction.CommitAsync(token);
            return UserOperationResult<TemporaryPasswordResponse>.Success(response);
        }
        catch (DbUpdateException exception) when (IsDuplicateUserName(exception))
        {
            return UserOperationResult<TemporaryPasswordResponse>.Failure(UserOperationError.Conflict);
        }
    }

    public Task<UserOperationResult<UserResponse>> UpdateAsync(Guid id, UpdateUserRequest request, CancellationToken token)
        => ModifyAsync(id, async user =>
        {
            var errors = request.Validate();
            if (errors.Count != 0) return UserOperationResult<UserResponse>.Failure(UserOperationError.Validation, errors);
            user.UserName = request.UserName!;
            user.DisplayName = request.DisplayName!.Trim();
            return await SaveAndDescribeAsync(user, token);
        }, token);

    public Task<UserOperationResult<UserResponse>> SetRolesAsync(Guid id, UpdateUserRolesRequest request, CancellationToken token)
        => ModifyAsync(id, async user =>
        {
            var errors = request.Validate();
            if (errors.Count != 0) return UserOperationResult<UserResponse>.Failure(UserOperationError.Validation, errors);
            var current = await users.GetRolesAsync(user);
            var removed = current.Except(request.Roles!, StringComparer.Ordinal).ToArray();
            var added = request.Roles!.Except(current, StringComparer.Ordinal).ToArray();
            if (removed.Length == 0 && added.Length == 0)
                return UserOperationResult<UserResponse>.Success((await GetAsync(user.Id, token))!);
            if (removed.Length != 0)
            {
                var result = await users.RemoveFromRolesAsync(user, removed);
                if (!result.Succeeded) return IdentityFailure<UserResponse>(result);
            }
            token.ThrowIfCancellationRequested();
            if (added.Length != 0)
            {
                var result = await users.AddToRolesAsync(user, added);
                if (!result.Succeeded) return IdentityFailure<UserResponse>(result);
            }
            return await SaveAndDescribeAsync(user, token);
        }, token);

    public Task<UserOperationResult<UserResponse>> SetActiveAsync(Guid id, bool active, CancellationToken token)
        => ModifyAsync(id, async user =>
        {
            if (user.IsActive == active) return UserOperationResult<UserResponse>.Failure(UserOperationError.Conflict);
            user.IsActive = active;
            return await SaveAndDescribeAsync(user, token);
        }, token);

    public Task<UserOperationResult<TemporaryPasswordResponse>> ResetPasswordAsync(Guid id, CancellationToken token)
        => ModifyAsync(id, async user =>
        {
            if (!user.IsActive) return UserOperationResult<TemporaryPasswordResponse>.Failure(UserOperationError.Conflict);
            var password = GenerateTemporaryPassword();
            var resetToken = await users.GeneratePasswordResetTokenAsync(user);
            var result = await users.ResetPasswordAsync(user, resetToken, password);
            if (!result.Succeeded) return IdentityFailure<TemporaryPasswordResponse>(result);
            user.MustChangePassword = true;
            user.UpdatedAt = DateTimeOffset.UtcNow;
            result = await users.UpdateAsync(user);
            if (!result.Succeeded) return IdentityFailure<TemporaryPasswordResponse>(result);
            return UserOperationResult<TemporaryPasswordResponse>.Success(new((await GetAsync(user.Id, token))!, password));
        }, token);

    public Task<UserOperationResult<bool>> ChangeRequiredPasswordAsync(Guid id, string securityStamp,
        ChangePasswordRequest request, CancellationToken token)
        => ModifyAsync(id, async user =>
        {
            if (!user.IsActive || user.SecurityStamp != securityStamp)
                return UserOperationResult<bool>.Failure(UserOperationError.Unauthorized);
            if (!user.MustChangePassword) return UserOperationResult<bool>.Failure(UserOperationError.Conflict);
            var errors = request.Validate();
            if (errors.Count != 0) return UserOperationResult<bool>.Failure(UserOperationError.Validation, errors);
            // CheckPasswordSignInAsync preserves the existing account lockout policy.
            var check = await signIn.CheckPasswordSignInAsync(user, request.CurrentPassword!, lockoutOnFailure: true);
            if (!check.Succeeded) return UserOperationResult<bool>.Failure(UserOperationError.Unauthorized);
            if (request.CurrentPassword == request.NewPassword)
                return UserOperationResult<bool>.Failure(UserOperationError.Validation,
                    new() { [nameof(request.NewPassword)] = ["Новый пароль должен отличаться от временного."] });
            var result = await users.ChangePasswordAsync(user, request.CurrentPassword!, request.NewPassword!);
            if (!result.Succeeded) return IdentityFailure<bool>(result);
            user.MustChangePassword = false;
            user.UpdatedAt = DateTimeOffset.UtcNow;
            result = await users.UpdateAsync(user);
            return result.Succeeded ? UserOperationResult<bool>.Success(true) : IdentityFailure<bool>(result);
        }, token, protectAdmin: false);

    private async Task<UserOperationResult<T>> ModifyAsync<T>(Guid id,
        Func<ApplicationUser, Task<UserOperationResult<T>>> operation, CancellationToken token, bool protectAdmin = true)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        try
        {
            // Serialize modifications to this account, including password-change/reset races.
            var user = await db.Users.FromSqlInterpolated($"SELECT * FROM \"AspNetUsers\" WHERE \"Id\" = {id} FOR UPDATE")
                .SingleOrDefaultAsync(token);
            if (user is null) return UserOperationResult<T>.Failure(UserOperationError.NotFound);
            if (protectAdmin && await users.IsInRoleAsync(user, AppRoles.Admin))
                return UserOperationResult<T>.Failure(UserOperationError.Forbidden);
            var result = await operation(user);
            // Failed password checks must persist AccessFailedCount/LockoutEnd.
            if (result.Error is null or UserOperationError.Unauthorized) await transaction.CommitAsync(token);
            return result;
        }
        catch (DbUpdateConcurrencyException)
        {
            return UserOperationResult<T>.Failure(UserOperationError.Conflict);
        }
        catch (DbUpdateException exception) when (IsDuplicateUserName(exception))
        {
            return UserOperationResult<T>.Failure(UserOperationError.Conflict);
        }
    }

    private async Task<UserOperationResult<UserResponse>> SaveAndDescribeAsync(ApplicationUser user, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        user.UpdatedAt = DateTimeOffset.UtcNow;
        var result = await users.UpdateSecurityStampAsync(user);
        return result.Succeeded ? UserOperationResult<UserResponse>.Success((await GetAsync(user.Id, token))!)
            : IdentityFailure<UserResponse>(result);
    }

    private async Task<IReadOnlyList<UserResponse>> DescribeAsync(IQueryable<ApplicationUser> source, CancellationToken token)
    {
        var page = await source.Select(user => new UserResponse(user.Id, user.UserName!, user.DisplayName,
            Array.Empty<string>(), user.IsActive, user.MustChangePassword, user.CreatedAt, user.UpdatedAt)).ToListAsync(token);
        if (page.Count == 0) return page;
        var ids = page.Select(user => user.Id).ToArray();
        var roles = await db.UserRoles.AsNoTracking().Where(link => ids.Contains(link.UserId))
            .Join(db.Roles.AsNoTracking(), link => link.RoleId, role => role.Id,
                (link, role) => new { link.UserId, role.Name }).ToListAsync(token);
        var lookup = roles.ToLookup(role => role.UserId, role => role.Name!);
        return page.Select(user => user with { Roles = lookup[user.Id].Order(StringComparer.Ordinal).ToArray() }).ToArray();
    }

    private static string GenerateTemporaryPassword() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)) + "aA1!";

    private static bool IsDuplicateUserName(DbUpdateException exception) => exception.InnerException is PostgresException
        { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "UserNameIndex" };

    private static UserOperationResult<T> IdentityFailure<T>(IdentityResult result)
    {
        if (result.Errors.Any(error => error.Code is "DuplicateUserName" or "ConcurrencyFailure"))
            return UserOperationResult<T>.Failure(UserOperationError.Conflict);
        // Never echo Identity descriptions, which can contain submitted values.
        return UserOperationResult<T>.Failure(UserOperationError.Validation,
            new() { ["User"] = ["Проверьте логин и пароль. Пароль: от 12 символов, 4 разных символа, цифра, оба регистра и спецсимвол."] });
    }
}
