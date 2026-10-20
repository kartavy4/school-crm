using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SchoolCRM.Infrastructure.Identity;

namespace SchoolCRM.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options)
{
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>(user =>
        {
            user.Property(x => x.DisplayName).IsRequired().HasMaxLength(200);
            user.ToTable("AspNetUsers", table => table.HasCheckConstraint(
                "CK_AspNetUsers_DisplayName_NotBlank",
                "length(btrim(\"DisplayName\")) > 0"));
        });
    }
}
