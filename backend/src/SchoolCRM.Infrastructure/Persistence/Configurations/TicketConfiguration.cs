using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SchoolCRM.Domain.Classrooms;
using SchoolCRM.Domain.Tickets;
using SchoolCRM.Infrastructure.Identity;
using EquipmentEntity = SchoolCRM.Domain.Equipment.Equipment;

namespace SchoolCRM.Infrastructure.Persistence.Configurations;

public sealed class TicketConfiguration : IEntityTypeConfiguration<Ticket>
{
    public const string NumberSequence = "TicketNumbers";
    public const string EquipmentForeignKey = "FK_Tickets_Equipment_EquipmentId";
    public const string ClassroomForeignKey = "FK_Tickets_Classrooms_ClassroomId";
    public const string AuthorForeignKey = "FK_Tickets_AspNetUsers_CreatedById";

    public void Configure(EntityTypeBuilder<Ticket> builder)
    {
        builder.ToTable("Tickets", table =>
        {
            table.HasCheckConstraint("CK_Tickets_Number", "\"Number\" ~ '^IT-[0-9]{6,19}$'");
            table.HasCheckConstraint("CK_Tickets_Title_NotBlank", "\"Title\" ~ '[^[:space:]]'");
            table.HasCheckConstraint("CK_Tickets_Description_NotBlank", "\"Description\" ~ '[^[:space:]]'");
            table.HasCheckConstraint("CK_Tickets_Category", "\"Category\" IN ('PrintersScanners', 'Computers', 'NetworkInternet', 'Software', 'ProjectorsInteractiveBoards', 'Accounts', 'Other')");
            table.HasCheckConstraint("CK_Tickets_Status", "\"Status\" IN ('New', 'InProgress', 'Waiting', 'Resolved', 'Closed')");
            table.HasCheckConstraint("CK_Tickets_Priority", "\"Priority\" IN ('Low', 'Normal', 'High', 'Critical')");
        });
        builder.HasKey(t => t.Id);
        // Npgsql maps a uint row version to PostgreSQL's existing system column xmin.
        builder.Property<uint>("Version").IsRowVersion();
        builder.HasIndex(t => t.CreatedById); // Preserve the Stage 4.1 index; this migration is additive.
        builder.HasIndex(t => new { t.CreatedAt, t.Id }).IsDescending();
        builder.HasIndex(t => new { t.CreatedById, t.CreatedAt, t.Id }).IsDescending(false, true, true);
        builder.Property(t => t.Number).IsRequired().HasMaxLength(Ticket.NumberMaxLength);
        builder.HasIndex(t => t.Number).IsUnique();
        builder.Property(t => t.Title).IsRequired().HasMaxLength(Ticket.TitleMaxLength);
        builder.Property(t => t.Description).IsRequired().HasMaxLength(Ticket.DescriptionMaxLength);
        builder.Property(t => t.Category).HasConversion<string>().IsRequired().HasMaxLength(64);
        builder.Property(t => t.Status).HasConversion<string>().IsRequired().HasMaxLength(16);
        builder.Property(t => t.Priority).HasConversion<string>().IsRequired().HasMaxLength(16);
        builder.Property(t => t.CreatedAt).HasColumnType("timestamp with time zone");
        builder.Property(t => t.UpdatedAt).HasColumnType("timestamp with time zone");
        builder.Property(t => t.ResolvedAt).HasColumnType("timestamp with time zone");
        builder.Property(t => t.ClosedAt).HasColumnType("timestamp with time zone");
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(t => t.CreatedById)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName(AuthorForeignKey);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(t => t.AssignedToId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Classroom>().WithMany().HasForeignKey(t => t.ClassroomId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName(ClassroomForeignKey);
        builder.HasOne<EquipmentEntity>().WithMany().HasForeignKey(t => t.EquipmentId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName(EquipmentForeignKey);
    }
}
