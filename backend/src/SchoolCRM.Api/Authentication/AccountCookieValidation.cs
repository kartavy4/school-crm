using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SchoolCRM.Infrastructure.Identity;
using SchoolCRM.Infrastructure.Persistence;

namespace SchoolCRM.Api.Authentication;

internal static class AccountCookieValidation
{
    internal const string PasswordChangeRequired = "SchoolCRM.PasswordChangeRequired";

    internal static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        var users = context.HttpContext.RequestServices.GetRequiredService<UserManager<ApplicationUser>>();
        var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
        var id = users.GetUserId(context.Principal!);
        var stamp = context.Principal?.FindFirst(users.Options.ClaimsIdentity.SecurityStampClaimType)?.Value;
        var account = Guid.TryParse(id, out var key)
            ? await db.Users.AsNoTracking().Where(user => user.Id == key)
                .Select(user => new { user.IsActive, user.SecurityStamp, user.MustChangePassword })
                .SingleOrDefaultAsync(context.HttpContext.RequestAborted)
            : null;
        // Check every authenticated request; keep Identity's periodic principal renewal as well.
        if (account is null || !account.IsActive || string.IsNullOrEmpty(stamp) || account.SecurityStamp != stamp)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
            return;
        }
        context.HttpContext.Items[PasswordChangeRequired] = account.MustChangePassword;
        await SecurityStampValidator.ValidatePrincipalAsync(context);
    }
}
