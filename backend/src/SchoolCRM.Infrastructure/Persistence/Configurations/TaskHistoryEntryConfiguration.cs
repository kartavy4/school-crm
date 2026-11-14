using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SchoolCRM.Domain.Tasks;
using SchoolCRM.Infrastructure.Identity;

namespace SchoolCRM.Infrastructure.Persistence.Configurations;

public sealed class TaskHistoryEntryConfiguration : IEntityTypeConfiguration<TaskHistoryEntry>
{
    public void Configure(EntityTypeBuilder<TaskHistoryEntry> builder)
    {
        builder.ToTable("TaskHistoryEntries", table =>
        {
            // Every event carries exactly the typed values appropriate to that operation.
            table.HasCheckConstraint("CK_TaskHistoryEntries_Values", """
                ("EventType" = 'Created' AND "OldStatus" IS NULL AND "NewStatus" IS NULL AND "OldPriority" IS NULL AND "NewPriority" IS NULL AND "OldDueDate" IS NULL AND "NewDueDate" IS NULL AND "OldAssigneeId" IS NULL AND "NewAssigneeId" IS NULL)
                OR ("EventType" = 'StatusChanged' AND "OldStatus" IS NOT NULL AND "NewStatus" IS NOT NULL AND "OldStatus" <> "NewStatus" AND "OldStatus" IN ('New','InProgress','Blocked') AND "NewStatus" IN ('New','InProgress','Blocked') AND "OldPriority" IS NULL AND "NewPriority" IS NULL AND "OldDueDate" IS NULL AND "NewDueDate" IS NULL AND "OldAssigneeId" IS NULL AND "NewAssigneeId" IS NULL)
                OR ("EventType" = 'Completed' AND "OldStatus" IS NOT NULL AND "NewStatus" IS NOT NULL AND "NewStatus" = 'Completed' AND "OldStatus" <> "NewStatus" AND "OldStatus" IN ('New','InProgress','Blocked') AND "OldPriority" IS NULL AND "NewPriority" IS NULL AND "OldDueDate" IS NULL AND "NewDueDate" IS NULL AND "OldAssigneeId" IS NULL AND "NewAssigneeId" IS NULL)
                OR ("EventType" = 'Cancelled' AND "OldStatus" IS NOT NULL AND "NewStatus" IS NOT NULL AND "NewStatus" = 'Cancelled' AND "OldStatus" <> "NewStatus" AND "OldStatus" IN ('New','InProgress','Blocked') AND "OldPriority" IS NULL AND "NewPriority" IS NULL AND "OldDueDate" IS NULL AND "NewDueDate" IS NULL AND "OldAssigneeId" IS NULL AND "NewAssigneeId" IS NULL)
                OR ("EventType" = 'PriorityChanged' AND "OldPriority" IS NOT NULL AND "NewPriority" IS NOT NULL AND "OldPriority" <> "NewPriority" AND "OldPriority" IN ('Low','Normal','High','Critical') AND "NewPriority" IN ('Low','Normal','High','Critical') AND "OldStatus" IS NULL AND "NewStatus" IS NULL AND "OldDueDate" IS NULL AND "NewDueDate" IS NULL AND "OldAssigneeId" IS NULL AND "NewAssigneeId" IS NULL)
                OR ("EventType" = 'DueDateChanged' AND "OldDueDate" IS NOT NULL AND "NewDueDate" IS NOT NULL AND "OldDueDate" <> "NewDueDate" AND "OldPriority" IS NULL AND "NewPriority" IS NULL AND "OldStatus" IS NULL AND "NewStatus" IS NULL AND "OldAssigneeId" IS NULL AND "NewAssigneeId" IS NULL)
                OR ("EventType" = 'AssigneeChanged' AND "OldAssigneeId" IS NOT NULL AND "NewAssigneeId" IS NOT NULL AND "OldAssigneeId" <> "NewAssigneeId" AND "OldStatus" IS NULL AND "NewStatus" IS NULL AND "OldPriority" IS NULL AND "NewPriority" IS NULL AND "OldDueDate" IS NULL AND "NewDueDate" IS NULL)
                """);
        });
        builder.HasKey(h => h.Id);
        builder.Property(h => h.EventType).HasConversion<string>().IsRequired().HasMaxLength(24);
        builder.Property(h => h.OldStatus).HasConversion<string>().HasMaxLength(16);
        builder.Property(h => h.NewStatus).HasConversion<string>().HasMaxLength(16);
        builder.Property(h => h.OldPriority).HasConversion<string>().HasMaxLength(16);
        builder.Property(h => h.NewPriority).HasConversion<string>().HasMaxLength(16);
        builder.Property(h => h.OldDueDate).HasColumnType("date");
        builder.Property(h => h.NewDueDate).HasColumnType("date");
        builder.Property(h => h.CreatedAt).HasColumnType("timestamp with time zone");
        builder.HasOne<WorkTask>().WithMany().HasForeignKey(h => h.TaskId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(h => h.ActorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(h => h.OldAssigneeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(h => h.NewAssigneeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(h => new { h.TaskId, h.CreatedAt, h.Id }).IsDescending(false, true, true);
    }
}
