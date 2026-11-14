using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SchoolCRM.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TaskCommentsAndHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TaskComments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TaskId = table.Column<Guid>(type: "uuid", nullable: false),
                    AuthorId = table.Column<Guid>(type: "uuid", nullable: false),
                    Text = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaskComments", x => x.Id);
                    table.CheckConstraint("CK_TaskComments_Text_NotBlank", "\"Text\" ~ '[^[:space:]]'");
                    table.ForeignKey(
                        name: "FK_TaskComments_AspNetUsers_AuthorId",
                        column: x => x.AuthorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TaskComments_WorkTasks_TaskId",
                        column: x => x.TaskId,
                        principalTable: "WorkTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TaskHistoryEntries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TaskId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorId = table.Column<Guid>(type: "uuid", nullable: false),
                    EventType = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    OldStatus = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    NewStatus = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    OldPriority = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    NewPriority = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    OldDueDate = table.Column<DateOnly>(type: "date", nullable: true),
                    NewDueDate = table.Column<DateOnly>(type: "date", nullable: true),
                    OldAssigneeId = table.Column<Guid>(type: "uuid", nullable: true),
                    NewAssigneeId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaskHistoryEntries", x => x.Id);
                    table.CheckConstraint("CK_TaskHistoryEntries_Values", "(\"EventType\" = 'Created' AND \"OldStatus\" IS NULL AND \"NewStatus\" IS NULL AND \"OldPriority\" IS NULL AND \"NewPriority\" IS NULL AND \"OldDueDate\" IS NULL AND \"NewDueDate\" IS NULL AND \"OldAssigneeId\" IS NULL AND \"NewAssigneeId\" IS NULL)\nOR (\"EventType\" = 'StatusChanged' AND \"OldStatus\" IS NOT NULL AND \"NewStatus\" IS NOT NULL AND \"OldStatus\" <> \"NewStatus\" AND \"OldStatus\" IN ('New','InProgress','Blocked') AND \"NewStatus\" IN ('New','InProgress','Blocked') AND \"OldPriority\" IS NULL AND \"NewPriority\" IS NULL AND \"OldDueDate\" IS NULL AND \"NewDueDate\" IS NULL AND \"OldAssigneeId\" IS NULL AND \"NewAssigneeId\" IS NULL)\nOR (\"EventType\" = 'Completed' AND \"OldStatus\" IS NOT NULL AND \"NewStatus\" IS NOT NULL AND \"NewStatus\" = 'Completed' AND \"OldStatus\" <> \"NewStatus\" AND \"OldStatus\" IN ('New','InProgress','Blocked') AND \"OldPriority\" IS NULL AND \"NewPriority\" IS NULL AND \"OldDueDate\" IS NULL AND \"NewDueDate\" IS NULL AND \"OldAssigneeId\" IS NULL AND \"NewAssigneeId\" IS NULL)\nOR (\"EventType\" = 'Cancelled' AND \"OldStatus\" IS NOT NULL AND \"NewStatus\" IS NOT NULL AND \"NewStatus\" = 'Cancelled' AND \"OldStatus\" <> \"NewStatus\" AND \"OldStatus\" IN ('New','InProgress','Blocked') AND \"OldPriority\" IS NULL AND \"NewPriority\" IS NULL AND \"OldDueDate\" IS NULL AND \"NewDueDate\" IS NULL AND \"OldAssigneeId\" IS NULL AND \"NewAssigneeId\" IS NULL)\nOR (\"EventType\" = 'PriorityChanged' AND \"OldPriority\" IS NOT NULL AND \"NewPriority\" IS NOT NULL AND \"OldPriority\" <> \"NewPriority\" AND \"OldPriority\" IN ('Low','Normal','High','Critical') AND \"NewPriority\" IN ('Low','Normal','High','Critical') AND \"OldStatus\" IS NULL AND \"NewStatus\" IS NULL AND \"OldDueDate\" IS NULL AND \"NewDueDate\" IS NULL AND \"OldAssigneeId\" IS NULL AND \"NewAssigneeId\" IS NULL)\nOR (\"EventType\" = 'DueDateChanged' AND \"OldDueDate\" IS NOT NULL AND \"NewDueDate\" IS NOT NULL AND \"OldDueDate\" <> \"NewDueDate\" AND \"OldPriority\" IS NULL AND \"NewPriority\" IS NULL AND \"OldStatus\" IS NULL AND \"NewStatus\" IS NULL AND \"OldAssigneeId\" IS NULL AND \"NewAssigneeId\" IS NULL)\nOR (\"EventType\" = 'AssigneeChanged' AND \"OldAssigneeId\" IS NOT NULL AND \"NewAssigneeId\" IS NOT NULL AND \"OldAssigneeId\" <> \"NewAssigneeId\" AND \"OldStatus\" IS NULL AND \"NewStatus\" IS NULL AND \"OldPriority\" IS NULL AND \"NewPriority\" IS NULL AND \"OldDueDate\" IS NULL AND \"NewDueDate\" IS NULL)");
                    table.ForeignKey(
                        name: "FK_TaskHistoryEntries_AspNetUsers_ActorId",
                        column: x => x.ActorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TaskHistoryEntries_AspNetUsers_NewAssigneeId",
                        column: x => x.NewAssigneeId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TaskHistoryEntries_AspNetUsers_OldAssigneeId",
                        column: x => x.OldAssigneeId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TaskHistoryEntries_WorkTasks_TaskId",
                        column: x => x.TaskId,
                        principalTable: "WorkTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TaskComments_AuthorId",
                table: "TaskComments",
                column: "AuthorId");

            migrationBuilder.CreateIndex(
                name: "IX_TaskComments_TaskId_CreatedAt_Id",
                table: "TaskComments",
                columns: new[] { "TaskId", "CreatedAt", "Id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_TaskHistoryEntries_ActorId",
                table: "TaskHistoryEntries",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_TaskHistoryEntries_NewAssigneeId",
                table: "TaskHistoryEntries",
                column: "NewAssigneeId");

            migrationBuilder.CreateIndex(
                name: "IX_TaskHistoryEntries_OldAssigneeId",
                table: "TaskHistoryEntries",
                column: "OldAssigneeId");

            migrationBuilder.CreateIndex(
                name: "IX_TaskHistoryEntries_TaskId_CreatedAt_Id",
                table: "TaskHistoryEntries",
                columns: new[] { "TaskId", "CreatedAt", "Id" },
                descending: new[] { false, true, true });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TaskComments");

            migrationBuilder.DropTable(
                name: "TaskHistoryEntries");
        }
    }
}
