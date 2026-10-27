using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SchoolCRM.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TicketCommentsAndHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TicketComments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TicketId = table.Column<Guid>(type: "uuid", nullable: false),
                    AuthorId = table.Column<Guid>(type: "uuid", nullable: false),
                    Text = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TicketComments", x => x.Id);
                    table.CheckConstraint("CK_TicketComments_Text_NotBlank", "\"Text\" ~ '[^[:space:]]'");
                    table.ForeignKey(
                        name: "FK_TicketComments_AspNetUsers_AuthorId",
                        column: x => x.AuthorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TicketComments_Tickets_TicketId",
                        column: x => x.TicketId,
                        principalTable: "Tickets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TicketHistoryEntries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TicketId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorId = table.Column<Guid>(type: "uuid", nullable: false),
                    EventType = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    OldStatus = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    NewStatus = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    OldPriority = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    NewPriority = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    OldAssigneeId = table.Column<Guid>(type: "uuid", nullable: true),
                    NewAssigneeId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TicketHistoryEntries", x => x.Id);
                    table.CheckConstraint("CK_TicketHistoryEntries_Values", "(\"EventType\" = 'Created' AND \"OldStatus\" IS NULL AND \"NewStatus\" IS NULL AND \"OldPriority\" IS NULL AND \"NewPriority\" IS NULL AND \"OldAssigneeId\" IS NULL AND \"NewAssigneeId\" IS NULL)\nOR (\"EventType\" IN ('StatusChanged','Closed') AND \"OldStatus\" IS NOT NULL AND \"NewStatus\" IS NOT NULL AND \"OldStatus\" <> \"NewStatus\" AND \"OldStatus\" IN ('New','InProgress','Waiting','Resolved','Closed') AND \"NewStatus\" IN ('New','InProgress','Waiting','Resolved','Closed') AND ((\"EventType\" = 'Closed') = (\"NewStatus\" = 'Closed')) AND \"OldPriority\" IS NULL AND \"NewPriority\" IS NULL AND \"OldAssigneeId\" IS NULL AND \"NewAssigneeId\" IS NULL)\nOR (\"EventType\" = 'PriorityChanged' AND \"OldPriority\" IS NOT NULL AND \"NewPriority\" IS NOT NULL AND \"OldPriority\" <> \"NewPriority\" AND \"OldPriority\" IN ('Low','Normal','High','Critical') AND \"NewPriority\" IN ('Low','Normal','High','Critical') AND \"OldStatus\" IS NULL AND \"NewStatus\" IS NULL AND \"OldAssigneeId\" IS NULL AND \"NewAssigneeId\" IS NULL)\nOR (\"EventType\" = 'AssigneeChanged' AND \"OldAssigneeId\" IS DISTINCT FROM \"NewAssigneeId\" AND \"OldStatus\" IS NULL AND \"NewStatus\" IS NULL AND \"OldPriority\" IS NULL AND \"NewPriority\" IS NULL)");
                    table.ForeignKey(
                        name: "FK_TicketHistoryEntries_AspNetUsers_ActorId",
                        column: x => x.ActorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TicketHistoryEntries_AspNetUsers_NewAssigneeId",
                        column: x => x.NewAssigneeId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TicketHistoryEntries_AspNetUsers_OldAssigneeId",
                        column: x => x.OldAssigneeId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TicketHistoryEntries_Tickets_TicketId",
                        column: x => x.TicketId,
                        principalTable: "Tickets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TicketComments_AuthorId",
                table: "TicketComments",
                column: "AuthorId");

            migrationBuilder.CreateIndex(
                name: "IX_TicketComments_TicketId_CreatedAt_Id",
                table: "TicketComments",
                columns: new[] { "TicketId", "CreatedAt", "Id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_TicketHistoryEntries_ActorId",
                table: "TicketHistoryEntries",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_TicketHistoryEntries_NewAssigneeId",
                table: "TicketHistoryEntries",
                column: "NewAssigneeId");

            migrationBuilder.CreateIndex(
                name: "IX_TicketHistoryEntries_OldAssigneeId",
                table: "TicketHistoryEntries",
                column: "OldAssigneeId");

            migrationBuilder.CreateIndex(
                name: "IX_TicketHistoryEntries_TicketId_CreatedAt_Id",
                table: "TicketHistoryEntries",
                columns: new[] { "TicketId", "CreatedAt", "Id" },
                descending: new[] { false, true, true });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TicketComments");

            migrationBuilder.DropTable(
                name: "TicketHistoryEntries");
        }
    }
}
