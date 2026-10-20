using Microsoft.AspNetCore.Identity;

namespace SchoolCRM.Infrastructure.Identity;

public sealed class ApplicationUser : IdentityUser<Guid>
{
    public ApplicationUser()
    {
        Id = Guid.NewGuid();
    }

    public required string DisplayName { get; set; }
}
