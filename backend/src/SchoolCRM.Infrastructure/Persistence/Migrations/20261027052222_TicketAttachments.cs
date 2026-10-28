using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SchoolCRM.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TicketAttachments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TicketAttachments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TicketId = table.Column<Guid>(type: "uuid", nullable: false),
                    UploadedById = table.Column<Guid>(type: "uuid", nullable: false),
                    OriginalFileName = table.Column<string>(type: "character varying(180)", maxLength: 180, nullable: false),
                    ContentType = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    Content = table.Column<byte[]>(type: "bytea", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TicketAttachments", x => x.Id);
                    table.CheckConstraint("CK_TicketAttachments_Date", "isfinite(\"CreatedAt\")");
                    table.CheckConstraint("CK_TicketAttachments_Ids", "\"Id\" <> '00000000-0000-0000-0000-000000000000' AND \"TicketId\" <> '00000000-0000-0000-0000-000000000000' AND \"UploadedById\" <> '00000000-0000-0000-0000-000000000000'");
                    table.CheckConstraint("CK_TicketAttachments_Name", "\"OriginalFileName\" = btrim(\"OriginalFileName\") AND \"OriginalFileName\" ~ '^[^.[:cntrl:]/\\\\:<>\"|?*⁄∕⧸／＼]+[.](jpg|jpeg|png|JPG|JPEG|PNG|[jJ][pP][eE]?[gG]|[pP][nN][gG])$'");
                    table.CheckConstraint("CK_TicketAttachments_Name_Unicode", "\"OriginalFileName\" !~ U&'[\\0001-\\001F\\007F-\\009F\\00AD\\0600-\\0605\\061C\\06DD\\070F\\0890-\\0891\\08E2\\180E\\200B-\\200F\\202A-\\202E\\2060-\\2064\\2066-\\206F\\FEFF\\FFF9-\\FFFB\\+010000-\\+10FFFF]' AND \"OriginalFileName\" = btrim(\"OriginalFileName\", U&'\\0009\\000A\\000B\\000C\\000D\\0020\\0085\\00A0\\1680\\2000\\2001\\2002\\2003\\2004\\2005\\2006\\2007\\2008\\2009\\200A\\2028\\2029\\202F\\205F\\3000')");
                    table.CheckConstraint("CK_TicketAttachments_Size", "\"SizeBytes\" BETWEEN 1 AND 10485760 AND octet_length(\"Content\") = \"SizeBytes\"");
                    table.CheckConstraint("CK_TicketAttachments_Type", "(lower(\"OriginalFileName\") ~ '[.](jpg|jpeg)$' AND \"ContentType\" = 'image/jpeg') OR (lower(\"OriginalFileName\") ~ '[.]png$' AND \"ContentType\" = 'image/png')");
                    table.ForeignKey(
                        name: "FK_TicketAttachments_AspNetUsers_UploadedById",
                        column: x => x.UploadedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TicketAttachments_Tickets_TicketId",
                        column: x => x.TicketId,
                        principalTable: "Tickets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TicketAttachments_TicketId_CreatedAt_Id",
                table: "TicketAttachments",
                columns: new[] { "TicketId", "CreatedAt", "Id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_TicketAttachments_UploadedById",
                table: "TicketAttachments",
                column: "UploadedById");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TicketAttachments");
        }
    }
}
