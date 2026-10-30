using SchoolCRM.Application.Authentication;

namespace SchoolCRM.Api.Authentication;

public static class AuthorizationPolicies
{
    public const string WorkTaskReader = "WorkTaskReader";
    public const string TicketReader = "TicketReader";
    public const string Admin = AppRoles.Admin;
    public const string Manager = AppRoles.Manager;
    public const string Teacher = AppRoles.Teacher;
}
