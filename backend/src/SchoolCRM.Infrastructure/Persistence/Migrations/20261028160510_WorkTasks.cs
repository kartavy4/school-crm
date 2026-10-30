using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SchoolCRM.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class WorkTasks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WorkTasks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    CreatedById = table.Column<Guid>(type: "uuid", nullable: false),
                    AssignedToId = table.Column<Guid>(type: "uuid", nullable: false),
                    EquipmentId = table.Column<Guid>(type: "uuid", nullable: true),
                    Priority = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    DueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CompletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkTasks", x => x.Id);
                    table.CheckConstraint("CK_WorkTasks_Dates", "isfinite(\"DueDate\") AND isfinite(\"CreatedAt\") AND (\"UpdatedAt\" IS NULL OR isfinite(\"UpdatedAt\")) AND (\"CompletedAt\" IS NULL OR isfinite(\"CompletedAt\"))");
                    table.CheckConstraint("CK_WorkTasks_Description", "\"Description\" IS NULL OR (\"Description\" ~ '[^[:space:]]' AND translate(\"Description\", E'\\r\\n\\t', '') !~ '[[:cntrl:]]')");
                    table.CheckConstraint("CK_WorkTasks_Ids", "\"Id\" <> '00000000-0000-0000-0000-000000000000' AND \"CreatedById\" <> '00000000-0000-0000-0000-000000000000' AND \"AssignedToId\" <> '00000000-0000-0000-0000-000000000000'");
                    table.CheckConstraint("CK_WorkTasks_Priority", "\"Priority\" IN ('Low', 'Normal', 'High', 'Critical')");
                    table.CheckConstraint("CK_WorkTasks_Status", "\"Status\" IN ('New', 'InProgress', 'Blocked', 'Completed', 'Cancelled')");
                    table.CheckConstraint("CK_WorkTasks_Title", "\"Title\" ~ '[^[:space:]]' AND \"Title\" !~ '[[:cntrl:]]'");
                    table.ForeignKey(
                        name: "FK_WorkTasks_AspNetUsers_AssignedToId",
                        column: x => x.AssignedToId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTasks_AspNetUsers_CreatedById",
                        column: x => x.CreatedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTasks_Equipment_EquipmentId",
                        column: x => x.EquipmentId,
                        principalTable: "Equipment",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WorkTasks_AssignedToId_CreatedAt_Id",
                table: "WorkTasks",
                columns: new[] { "AssignedToId", "CreatedAt", "Id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_WorkTasks_CreatedById_CreatedAt_Id",
                table: "WorkTasks",
                columns: new[] { "CreatedById", "CreatedAt", "Id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_WorkTasks_EquipmentId",
                table: "WorkTasks",
                column: "EquipmentId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WorkTasks");
        }
    }
}
