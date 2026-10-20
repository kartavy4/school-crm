namespace SchoolCRM.Application.Authentication;

public sealed record LoginRequest(string? UserName, string? Password)
{
    public Dictionary<string, string[]> Validate()
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(UserName) || UserName.Length > 256)
            errors[nameof(UserName)] = ["Укажите имя пользователя длиной до 256 символов."];
        if (string.IsNullOrEmpty(Password) || Password.Length > 256)
            errors[nameof(Password)] = ["Укажите пароль длиной до 256 символов."];
        return errors;
    }
}
