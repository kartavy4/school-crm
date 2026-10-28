using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SchoolCRM.Domain.Tickets;
using SchoolCRM.Infrastructure.Identity;

namespace SchoolCRM.Infrastructure.Persistence.Configurations;

public sealed class TicketAttachmentConfiguration : IEntityTypeConfiguration<TicketAttachment>
{
    public void Configure(EntityTypeBuilder<TicketAttachment> builder)
    {
        builder.ToTable("TicketAttachments", t =>
        {
            t.HasCheckConstraint("CK_TicketAttachments_Size", $"\"SizeBytes\" BETWEEN 1 AND {TicketAttachment.MaxFileSize} AND octet_length(\"Content\") = \"SizeBytes\"");
            t.HasCheckConstraint("CK_TicketAttachments_Name", "\"OriginalFileName\" = btrim(\"OriginalFileName\") AND \"OriginalFileName\" ~ '^[^.[:cntrl:]/\\\\:<>\"|?*⁄∕⧸／＼]+[.](jpg|jpeg|png|JPG|JPEG|PNG|[jJ][pP][eE]?[gG]|[pP][nN][gG])$'");
            t.HasCheckConstraint("CK_TicketAttachments_Name_Unicode", "\"OriginalFileName\" !~ U&'[\\0001-\\001F\\007F-\\009F\\00AD\\0600-\\0605\\061C\\06DD\\070F\\0890-\\0891\\08E2\\180E\\200B-\\200F\\202A-\\202E\\2060-\\2064\\2066-\\206F\\FEFF\\FFF9-\\FFFB\\+010000-\\+10FFFF]' AND \"OriginalFileName\" = btrim(\"OriginalFileName\", U&'\\0009\\000A\\000B\\000C\\000D\\0020\\0085\\00A0\\1680\\2000\\2001\\2002\\2003\\2004\\2005\\2006\\2007\\2008\\2009\\200A\\2028\\2029\\202F\\205F\\3000')");
            t.HasCheckConstraint("CK_TicketAttachments_Type", "(lower(\"OriginalFileName\") ~ '[.](jpg|jpeg)$' AND \"ContentType\" = 'image/jpeg') OR (lower(\"OriginalFileName\") ~ '[.]png$' AND \"ContentType\" = 'image/png')");
            t.HasCheckConstraint("CK_TicketAttachments_Ids", "\"Id\" <> '00000000-0000-0000-0000-000000000000' AND \"TicketId\" <> '00000000-0000-0000-0000-000000000000' AND \"UploadedById\" <> '00000000-0000-0000-0000-000000000000'");
            t.HasCheckConstraint("CK_TicketAttachments_Date", "isfinite(\"CreatedAt\")");
        });
        builder.HasKey(a => a.Id);
        builder.Property(a => a.OriginalFileName).IsRequired().HasMaxLength(TicketAttachment.FileNameMaxLength);
        builder.Property(a => a.ContentType).IsRequired().HasMaxLength(10);
        builder.Property(a => a.Content).IsRequired().HasColumnType("bytea");
        builder.Property(a => a.CreatedAt).HasColumnType("timestamp with time zone");
        builder.HasOne<Ticket>().WithMany().HasForeignKey(a => a.TicketId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(a => a.UploadedById).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(a => new { a.TicketId, a.CreatedAt, a.Id }).IsDescending(false, true, true);
    }
}
