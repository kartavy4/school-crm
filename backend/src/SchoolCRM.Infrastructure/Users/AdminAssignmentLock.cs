using Microsoft.EntityFrameworkCore;
using SchoolCRM.Application.Authentication;
using SchoolCRM.Infrastructure.Persistence;

namespace SchoolCRM.Infrastructure.Users;

internal static class AdminAssignmentLock
{
    // Caller owns a transaction. Hold both activity and the actual role membership until commit.
    internal static async Task<bool> AcquireAsync(AppDbContext db, Guid userId, CancellationToken token)
    {
        var users = await db.Users.FromSqlInterpolated($"SELECT * FROM \"AspNetUsers\" WHERE \"Id\" = {userId} FOR UPDATE")
            .AsNoTracking().ToListAsync(token);
        if (users.Count != 1 || !users[0].IsActive) return false;
        var memberships = await db.Database.SqlQuery<Guid>($"""
            SELECT ur."UserId" AS "Value" FROM "AspNetUserRoles" ur
            JOIN "AspNetRoles" r ON r."Id" = ur."RoleId"
            WHERE ur."UserId" = {userId} AND r."Name" = {AppRoles.Admin} FOR SHARE OF ur, r
            """).ToListAsync(token);
        return memberships.Count != 0;
    }
}
