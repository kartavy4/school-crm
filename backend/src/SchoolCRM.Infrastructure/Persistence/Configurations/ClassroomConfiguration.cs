using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SchoolCRM.Domain.Classrooms;

namespace SchoolCRM.Infrastructure.Persistence.Configurations;

public sealed class ClassroomConfiguration : IEntityTypeConfiguration<Classroom>
{
    public const string NumberIndex = "IX_Classrooms_NormalizedNumber";

    public void Configure(EntityTypeBuilder<Classroom> builder)
    {
        builder.ToTable("Classrooms", table => table.HasCheckConstraint("CK_Classrooms_Number_NotBlank",
            "length(btrim(\"Number\")) > 0"));
        builder.HasKey(classroom => classroom.Id);
        builder.Property(classroom => classroom.Number).IsRequired().HasMaxLength(Classroom.NumberMaxLength);
        builder.Property(classroom => classroom.Name).HasMaxLength(Classroom.NameMaxLength);
        builder.Property(classroom => classroom.Description).HasMaxLength(Classroom.DescriptionMaxLength);
        builder.Property(classroom => classroom.CreatedAt).HasColumnType("timestamp with time zone");
        builder.Property(classroom => classroom.UpdatedAt).HasColumnType("timestamp with time zone");
        // PostgreSQL owns case normalization, so writes from any client use the same rule.
        builder.Property<string>("NormalizedNumber").IsRequired().HasMaxLength(Classroom.NumberMaxLength)
            .HasComputedColumnSql("upper(btrim(\"Number\"))", stored: true);
        builder.HasIndex("NormalizedNumber").IsUnique().HasDatabaseName(NumberIndex);
    }
}
