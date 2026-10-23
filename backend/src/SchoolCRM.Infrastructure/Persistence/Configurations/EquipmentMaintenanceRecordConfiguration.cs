using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SchoolCRM.Domain.Equipment;
using SchoolCRM.Infrastructure.Identity;
using EquipmentEntity = SchoolCRM.Domain.Equipment.Equipment;

namespace SchoolCRM.Infrastructure.Persistence.Configurations;

public sealed class EquipmentMaintenanceRecordConfiguration : IEntityTypeConfiguration<EquipmentMaintenanceRecord>
{
    public const string EquipmentForeignKey = "FK_EquipmentMaintenanceRecords_Equipment_EquipmentId";
    public const string AuthorForeignKey = "FK_EquipmentMaintenanceRecords_AspNetUsers_CreatedByUserId";

    public void Configure(EntityTypeBuilder<EquipmentMaintenanceRecord> builder)
    {
        builder.ToTable("EquipmentMaintenanceRecords", table => table.HasCheckConstraint(
            "CK_EquipmentMaintenanceRecords_Description_NotBlank", "\"Description\" ~ '[^[:space:]]'"));
        builder.HasKey(r => r.Id);
        builder.Property(r => r.EquipmentId).IsRequired();
        builder.Property(r => r.PerformedOn).IsRequired().HasColumnType("date");
        builder.Property(r => r.Description).IsRequired().HasMaxLength(EquipmentMaintenanceRecord.DescriptionMaxLength);
        builder.Property(r => r.CreatedByUserId).IsRequired();
        builder.Property(r => r.CreatedAt).IsRequired().HasColumnType("timestamp with time zone");
        builder.HasOne<EquipmentEntity>().WithMany().HasForeignKey(r => r.EquipmentId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName(EquipmentForeignKey);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(r => r.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName(AuthorForeignKey);
        builder.HasIndex(r => new { r.EquipmentId, r.PerformedOn, r.CreatedAt, r.Id }).IsDescending(false, true, true, true);
    }
}
