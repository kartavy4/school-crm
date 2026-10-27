using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SchoolCRM.Domain.Tickets;
using SchoolCRM.Infrastructure.Identity;

namespace SchoolCRM.Infrastructure.Persistence.Configurations;

public sealed class TicketHistoryEntryConfiguration : IEntityTypeConfiguration<TicketHistoryEntry>
{
    public void Configure(EntityTypeBuilder<TicketHistoryEntry> builder)
    {
        builder.ToTable("TicketHistoryEntries", table =>
        {
            // Every event has exactly the typed values appropriate to that operation.
            table.HasCheckConstraint("CK_TicketHistoryEntries_Values", """
                ("EventType" = 'Created' AND "OldStatus" IS NULL AND "NewStatus" IS NULL AND "OldPriority" IS NULL AND "NewPriority" IS NULL AND "OldAssigneeId" IS NULL AND "NewAssigneeId" IS NULL)
                OR ("EventType" IN ('StatusChanged','Closed') AND "OldStatus" IS NOT NULL AND "NewStatus" IS NOT NULL AND "OldStatus" <> "NewStatus" AND "OldStatus" IN ('New','InProgress','Waiting','Resolved','Closed') AND "NewStatus" IN ('New','InProgress','Waiting','Resolved','Closed') AND (("EventType" = 'Closed') = ("NewStatus" = 'Closed')) AND "OldPriority" IS NULL AND "NewPriority" IS NULL AND "OldAssigneeId" IS NULL AND "NewAssigneeId" IS NULL)
                OR ("EventType" = 'PriorityChanged' AND "OldPriority" IS NOT NULL AND "NewPriority" IS NOT NULL AND "OldPriority" <> "NewPriority" AND "OldPriority" IN ('Low','Normal','High','Critical') AND "NewPriority" IN ('Low','Normal','High','Critical') AND "OldStatus" IS NULL AND "NewStatus" IS NULL AND "OldAssigneeId" IS NULL AND "NewAssigneeId" IS NULL)
                OR ("EventType" = 'AssigneeChanged' AND "OldAssigneeId" IS DISTINCT FROM "NewAssigneeId" AND "OldStatus" IS NULL AND "NewStatus" IS NULL AND "OldPriority" IS NULL AND "NewPriority" IS NULL)
                """);
        });
        builder.HasKey(h => h.Id);
        builder.Property(h => h.EventType).HasConversion<string>().IsRequired().HasMaxLength(24);
        builder.Property(h => h.OldStatus).HasConversion<string>().HasMaxLength(16);
        builder.Property(h => h.NewStatus).HasConversion<string>().HasMaxLength(16);
        builder.Property(h => h.OldPriority).HasConversion<string>().HasMaxLength(16);
        builder.Property(h => h.NewPriority).HasConversion<string>().HasMaxLength(16);
        builder.Property(h => h.CreatedAt).HasColumnType("timestamp with time zone");
        builder.HasOne<Ticket>().WithMany().HasForeignKey(h => h.TicketId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(h => h.ActorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(h => h.OldAssigneeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(h => h.NewAssigneeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(h => new { h.TicketId, h.CreatedAt, h.Id }).IsDescending(false, true, true);
    }
}
