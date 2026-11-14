using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SchoolCRM.Infrastructure.Identity;
using SchoolCRM.Domain.Classrooms;
using SchoolCRM.Infrastructure.Persistence.Configurations;

namespace SchoolCRM.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<Domain.Equipment.Equipment> Equipment => Set<Domain.Equipment.Equipment>();

    public DbSet<Classroom> Classrooms => Set<Classroom>();

    public DbSet<Domain.Equipment.EquipmentMaintenanceRecord> EquipmentMaintenanceRecords => Set<Domain.Equipment.EquipmentMaintenanceRecord>();

    public DbSet<Domain.Tickets.Ticket> Tickets => Set<Domain.Tickets.Ticket>();

    public DbSet<Domain.Tickets.TicketComment> TicketComments => Set<Domain.Tickets.TicketComment>();
    public DbSet<Domain.Tickets.TicketAttachment> TicketAttachments => Set<Domain.Tickets.TicketAttachment>();
    public DbSet<Domain.Tickets.TicketHistoryEntry> TicketHistoryEntries => Set<Domain.Tickets.TicketHistoryEntry>();

    public DbSet<Domain.Tasks.WorkTask> WorkTasks => Set<Domain.Tasks.WorkTask>();
    public DbSet<Domain.Tasks.TaskComment> TaskComments => Set<Domain.Tasks.TaskComment>();
    public DbSet<Domain.Tasks.TaskHistoryEntry> TaskHistoryEntries => Set<Domain.Tasks.TaskHistoryEntry>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasSequence<long>(TicketConfiguration.NumberSequence).StartsAt(1);
        builder.ApplyConfiguration(new WorkTaskConfiguration());
        builder.ApplyConfiguration(new TaskCommentConfiguration());
        builder.ApplyConfiguration(new TaskHistoryEntryConfiguration());
        builder.ApplyConfiguration(new TicketConfiguration());
        builder.ApplyConfiguration(new TicketCommentConfiguration());
        builder.ApplyConfiguration(new TicketAttachmentConfiguration());
        builder.ApplyConfiguration(new TicketHistoryEntryConfiguration());
        builder.ApplyConfiguration(new ClassroomConfiguration());
        builder.ApplyConfiguration(new EquipmentConfiguration());
        builder.ApplyConfiguration(new EquipmentMaintenanceRecordConfiguration());

        builder.Entity<ApplicationUser>(user =>
        {
            user.Property(x => x.DisplayName).IsRequired().HasMaxLength(200);
            user.Property(x => x.IsActive).HasDefaultValue(true);
            user.Property(x => x.MustChangePassword).HasDefaultValue(false);
            user.Property(x => x.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
            user.ToTable("AspNetUsers", table => table.HasCheckConstraint(
                "CK_AspNetUsers_DisplayName_NotBlank",
                "length(btrim(\"DisplayName\")) > 0"));
        });
    }
}
