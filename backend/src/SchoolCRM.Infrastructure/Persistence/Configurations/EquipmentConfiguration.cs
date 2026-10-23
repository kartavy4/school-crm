using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SchoolCRM.Domain.Classrooms;
using EquipmentEntity = SchoolCRM.Domain.Equipment.Equipment;

namespace SchoolCRM.Infrastructure.Persistence.Configurations;

public sealed class EquipmentConfiguration : IEntityTypeConfiguration<EquipmentEntity>
{
    public const string ClassroomForeignKey = "FK_Equipment_Classrooms_ClassroomId";

    public void Configure(EntityTypeBuilder<EquipmentEntity> builder)
    {
        builder.ToTable("Equipment", table =>
        {
            table.HasCheckConstraint("CK_Equipment_Name_NotBlank", "length(btrim(\"Name\")) > 0");
            table.HasCheckConstraint("CK_Equipment_Type", "\"Type\" IN ('Printer', 'Switch', 'Computer', 'Scanner', 'Projector', 'Router', 'AccessPoint', 'Other')");
            table.HasCheckConstraint("CK_Equipment_Status", "\"Status\" IN ('Active', 'Repair', 'Reserve', 'Retired')");
        });
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Name).IsRequired().HasMaxLength(EquipmentEntity.NameMaxLength);
        builder.Property(e => e.Manufacturer).HasMaxLength(EquipmentEntity.ManufacturerMaxLength);
        builder.Property(e => e.Model).HasMaxLength(EquipmentEntity.ModelMaxLength);
        builder.Property(e => e.SerialNumber).HasMaxLength(EquipmentEntity.NumberMaxLength);
        builder.Property(e => e.InventoryNumber).HasMaxLength(EquipmentEntity.NumberMaxLength);
        builder.Property(e => e.IpAddress).HasMaxLength(EquipmentEntity.IpMaxLength);
        builder.Property(e => e.MacAddress).HasMaxLength(EquipmentEntity.MacMaxLength);
        builder.Property(e => e.LocationDescription).HasMaxLength(EquipmentEntity.LocationMaxLength);
        builder.Property(e => e.Notes).HasMaxLength(EquipmentEntity.NotesMaxLength);
        builder.Property(e => e.Type).HasConversion<string>().IsRequired().HasMaxLength(32);
        builder.Property(e => e.Status).HasConversion<string>().IsRequired().HasMaxLength(16);
        builder.Property(e => e.CreatedAt).HasColumnType("timestamp with time zone");
        builder.Property(e => e.UpdatedAt).HasColumnType("timestamp with time zone");
        builder.HasOne<Classroom>().WithMany().HasForeignKey(e => e.ClassroomId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName(ClassroomForeignKey);
        builder.HasIndex(e => e.ClassroomId);
        builder.HasIndex(e => new { e.CreatedAt, e.Id });
    }
}
