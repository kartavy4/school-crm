using SchoolCRM.Application.Authentication;

namespace SchoolCRM.Application.Users;

public sealed record UserResponse(Guid Id, string UserName, string DisplayName, IReadOnlyList<string> Roles,
    bool IsActive, bool MustChangePassword, DateTimeOffset CreatedAt, DateTimeOffset? UpdatedAt);

public sealed record UserPage(IReadOnlyList<UserResponse> Items, int Page, int PageSize, int TotalCount);

// The secret exists only in this one response. Subsequent reads return UserResponse.
public sealed record TemporaryPasswordResponse(UserResponse User, string TemporaryPassword);

public sealed record UserListQuery(int Page = 1, int PageSize = 20, string? Search = null,
    string? Role = null, bool? IsActive = null)
{
    public Dictionary<string, string[]> Validate()
    {
        var errors = new Dictionary<string, string[]>();
        if (Page < 1 || Page > 1_000_000) errors[nameof(Page)] = ["Номер страницы должен быть от 1 до 1000000."];
        if (PageSize < 1 || PageSize > 100) errors[nameof(PageSize)] = ["Размер страницы должен быть от 1 до 100."];
        if (Search is { Length: > 256 } || Search?.Any(char.IsControl) == true)
            errors[nameof(Search)] = ["Поисковая строка должна содержать до 256 символов без управляющих символов."];
        if (Role is not null && Role is not (AppRoles.Admin or AppRoles.Manager or AppRoles.Teacher))
            errors[nameof(Role)] = ["Укажите существующую роль."];
        return errors;
    }
}

public sealed record CreateUserRequest(string? UserName, string? DisplayName, string[]? Roles)
{
    public Dictionary<string, string[]> Validate()
    {
        var errors = UserInputValidation.Profile(UserName, DisplayName);
        UserInputValidation.Roles(Roles, errors);
        return errors;
    }
}

public sealed record UpdateUserRequest(string? UserName, string? DisplayName)
{
    public Dictionary<string, string[]> Validate() => UserInputValidation.Profile(UserName, DisplayName);
}

public sealed record UpdateUserRolesRequest(string[]? Roles)
{
    public Dictionary<string, string[]> Validate()
    {
        var errors = new Dictionary<string, string[]>();
        UserInputValidation.Roles(Roles, errors);
        return errors;
    }
}

public sealed record ChangePasswordRequest(string? CurrentPassword, string? NewPassword)
{
    public Dictionary<string, string[]> Validate()
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrEmpty(CurrentPassword) || CurrentPassword.Length > 256)
            errors[nameof(CurrentPassword)] = ["Введите текущий пароль длиной до 256 символов."];
        if (string.IsNullOrEmpty(NewPassword) || NewPassword.Length > 256)
            errors[nameof(NewPassword)] = ["Введите новый пароль длиной до 256 символов."];
        return errors;
    }
}

internal static class UserInputValidation
{
    public static Dictionary<string, string[]> Profile(string? userName, string? displayName)
    {
        var errors = new Dictionary<string, string[]>();
        // Match Identity's existing default AllowedUserNameCharacters; Identity validates again on save.
        const string allowed = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-._@+";
        if (string.IsNullOrEmpty(userName) || userName.Length > 256 || userName.Any(c => !allowed.Contains(c)))
            errors["UserName"] = ["Логин: 1–256 символов, латинские буквы, цифры и -._@+."];
        if (string.IsNullOrWhiteSpace(displayName) || displayName.Length > 200 || displayName.Any(char.IsControl))
            errors["DisplayName"] = ["Укажите имя длиной до 200 символов без управляющих символов."];
        return errors;
    }

    public static void Roles(string[]? roles, Dictionary<string, string[]> errors)
    {
        if (roles is null || roles.Length is < 1 or > 2 ||
            roles.Any(role => role is not (AppRoles.Manager or AppRoles.Teacher)) ||
            roles.Distinct(StringComparer.Ordinal).Count() != roles.Length)
            errors["Roles"] = ["Назначьте Teacher, Manager или обе роли без повторений. Изменение роли Admin запрещено."];
    }
}
