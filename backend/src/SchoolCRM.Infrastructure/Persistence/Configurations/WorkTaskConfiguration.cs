using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SchoolCRM.Domain.Tasks;
using SchoolCRM.Infrastructure.Identity;

namespace SchoolCRM.Infrastructure.Persistence.Configurations;

public sealed class WorkTaskConfiguration : IEntityTypeConfiguration<WorkTask>
{
    public void Configure(EntityTypeBuilder<WorkTask> builder)
    {
        builder.ToTable("WorkTasks", table =>
        {
            table.HasCheckConstraint("CK_WorkTasks_Title", "\"Title\" ~ '[^[:space:]]' AND \"Title\" !~ '[[:cntrl:]]'");
            table.HasCheckConstraint("CK_WorkTasks_Description", "\"Description\" IS NULL OR (\"Description\" ~ '[^[:space:]]' AND translate(\"Description\", E'\\r\\n\\t', '') !~ '[[:cntrl:]]')");
            table.HasCheckConstraint("CK_WorkTasks_Priority", "\"Priority\" IN ('Low', 'Normal', 'High', 'Critical')");
            table.HasCheckConstraint("CK_WorkTasks_Status", "\"Status\" IN ('New', 'InProgress', 'Blocked', 'Completed', 'Cancelled')");
            table.HasCheckConstraint("CK_WorkTasks_Ids", "\"Id\" <> '00000000-0000-0000-0000-000000000000' AND \"CreatedById\" <> '00000000-0000-0000-0000-000000000000' AND \"AssignedToId\" <> '00000000-0000-0000-0000-000000000000'");
            table.HasCheckConstraint("CK_WorkTasks_Dates", "isfinite(\"DueDate\") AND isfinite(\"CreatedAt\") AND (\"UpdatedAt\" IS NULL OR isfinite(\"UpdatedAt\")) AND (\"CompletedAt\" IS NULL OR isfinite(\"CompletedAt\"))");
        });
        builder.HasKey(t => t.Id);
        builder.Property<uint>("Version").IsRowVersion();
        builder.Property(t => t.Title).IsRequired().HasMaxLength(WorkTask.TitleMaxLength);
        builder.Property(t => t.Description).HasMaxLength(WorkTask.DescriptionMaxLength);
        builder.Property(t => t.Priority).HasConversion<string>().IsRequired().HasMaxLength(16);
        builder.Property(t => t.Status).HasConversion<string>().IsRequired().HasMaxLength(16);
        builder.Property(t => t.DueDate).HasColumnType("date");
        builder.Property(t => t.CreatedAt).HasColumnType("timestamp with time zone");
        builder.Property(t => t.UpdatedAt).HasColumnType("timestamp with time zone");
        builder.Property(t => t.CompletedAt).HasColumnType("timestamp with time zone");
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(t => t.CreatedById).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(t => t.AssignedToId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Domain.Equipment.Equipment>().WithMany().HasForeignKey(t => t.EquipmentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(t => new { t.CreatedById, t.CreatedAt, t.Id }).IsDescending(false, true, true);
        builder.HasIndex(t => new { t.AssignedToId, t.CreatedAt, t.Id }).IsDescending(false, true, true);
        // No global/date index until a query actually filters on those fields.
    }
}
