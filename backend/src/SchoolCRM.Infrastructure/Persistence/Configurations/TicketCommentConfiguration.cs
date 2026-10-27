using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SchoolCRM.Domain.Tickets;
using SchoolCRM.Infrastructure.Identity;

namespace SchoolCRM.Infrastructure.Persistence.Configurations;

public sealed class TicketCommentConfiguration : IEntityTypeConfiguration<TicketComment>
{
    public void Configure(EntityTypeBuilder<TicketComment> builder)
    {
        builder.ToTable("TicketComments", t => t.HasCheckConstraint("CK_TicketComments_Text_NotBlank", "\"Text\" ~ '[^[:space:]]'"));
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Text).IsRequired().HasMaxLength(TicketComment.TextMaxLength);
        builder.Property(c => c.CreatedAt).HasColumnType("timestamp with time zone");
        builder.HasOne<Ticket>().WithMany().HasForeignKey(c => c.TicketId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(c => c.AuthorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(c => new { c.TicketId, c.CreatedAt, c.Id }).IsDescending(false, true, true);
    }
}
