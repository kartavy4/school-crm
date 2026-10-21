using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using SchoolCRM.Application.Authentication;
using SchoolCRM.Infrastructure.Identity;

namespace SchoolCRM.Api.Authentication;

// SignInManager is an HTTP authentication integration; persistence stays in Infrastructure.
public sealed class AuthSessionService(
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signIn,
    DummyPasswordVerifier dummyPassword)
{
    public async Task<CurrentUserResponse?> LoginAsync(LoginRequest request, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var user = await users.FindByNameAsync(request.UserName!);
        if (user is null)
        {
            // Unknown usernames still incur password hashing work.
            dummyPassword.Verify(request.Password!);
            return null;
        }

        if (!user.IsActive)
        {
            dummyPassword.Verify(request.Password!);
            return null;
        }

        var result = await signIn.PasswordSignInAsync(user, request.Password!,
            isPersistent: false, lockoutOnFailure: true);
        if (!result.Succeeded)
        {
            if (result.IsLockedOut || result.IsNotAllowed || result.RequiresTwoFactor)
                dummyPassword.Verify(request.Password!);
            return null;
        }
        return await DescribeAsync(user, token);
    }

    public async Task<CurrentUserResponse?> GetCurrentAsync(ClaimsPrincipal principal, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var user = await users.GetUserAsync(principal);
        return user is null || !user.IsActive ? null : await DescribeAsync(user, token);
    }

    public Task LogoutAsync() => signIn.SignOutAsync();

    private async Task<CurrentUserResponse> DescribeAsync(ApplicationUser user, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var roles = await users.GetRolesAsync(user);
        return new(user.Id, user.UserName!, user.DisplayName, roles.Order(StringComparer.Ordinal).ToArray(), user.MustChangePassword);
    }
}

public sealed class DummyPasswordVerifier
{
    private readonly ApplicationUser user = new() { DisplayName = "Password verification" };
    private readonly PasswordHasher<ApplicationUser> hasher;
    private readonly string hash;

    public DummyPasswordVerifier(IOptions<PasswordHasherOptions> options)
    {
        hasher = new PasswordHasher<ApplicationUser>(options);
        hash = hasher.HashPassword(user, Guid.NewGuid().ToString("N"));
    }

    public void Verify(string password) => hasher.VerifyHashedPassword(user, hash, password);
}
