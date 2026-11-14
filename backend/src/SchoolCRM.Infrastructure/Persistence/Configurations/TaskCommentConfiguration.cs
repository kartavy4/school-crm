using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SchoolCRM.Domain.Tasks;
using SchoolCRM.Infrastructure.Identity;

namespace SchoolCRM.Infrastructure.Persistence.Configurations;

public sealed class TaskCommentConfiguration : IEntityTypeConfiguration<TaskComment>
{
    public void Configure(EntityTypeBuilder<TaskComment> builder)
    {
        builder.ToTable("TaskComments", t => t.HasCheckConstraint("CK_TaskComments_Text_NotBlank", "\"Text\" ~ '[^[:space:]]'"));
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Text).IsRequired().HasMaxLength(TaskComment.TextMaxLength);
        builder.Property(c => c.CreatedAt).HasColumnType("timestamp with time zone");
        builder.HasOne<WorkTask>().WithMany().HasForeignKey(c => c.TaskId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(c => c.AuthorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(c => new { c.TaskId, c.CreatedAt, c.Id }).IsDescending(false, true, true);
    }
}
