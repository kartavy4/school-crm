namespace SchoolCRM.Application.Authentication;

public sealed record CurrentUserResponse(Guid Id, string UserName, string DisplayName, IReadOnlyList<string> Roles,
    bool MustChangePassword = false);
