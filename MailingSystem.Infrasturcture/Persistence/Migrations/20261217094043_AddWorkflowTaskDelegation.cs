using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MailingSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkflowTaskDelegation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // SQLite can add a nullable reference in place, preserving the task table and its indexes.
            migrationBuilder.Sql("""
                ALTER TABLE "WorkflowTasks" ADD COLUMN "DelegatedToUserId" TEXT
                    CONSTRAINT "FK_WorkflowTasks_Users_DelegatedToUserId" REFERENCES "Users" ("Id") ON DELETE RESTRICT;
                """);

            migrationBuilder.CreateTable(
                name: "WorkflowTaskDelegations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    WorkflowTaskId = table.Column<Guid>(type: "TEXT", nullable: false),
                    DelegatedById = table.Column<Guid>(type: "TEXT", nullable: false),
                    DelegatedToId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Reason = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    EndedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    RevokedAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkflowTaskDelegations", x => x.Id);
                    table.CheckConstraint("CK_WorkflowTaskDelegations_DifferentUsers", "\"DelegatedById\" <> \"DelegatedToId\"");
                    table.CheckConstraint("CK_WorkflowTaskDelegations_Revocation", "\"RevokedAt\" IS NULL OR \"EndedAt\" IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_WorkflowTaskDelegations_Users_DelegatedById",
                        column: x => x.DelegatedById,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkflowTaskDelegations_Users_DelegatedToId",
                        column: x => x.DelegatedToId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkflowTaskDelegations_WorkflowTasks_WorkflowTaskId",
                        column: x => x.WorkflowTaskId,
                        principalTable: "WorkflowTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowTasks_DelegatedToUserId_Status",
                table: "WorkflowTasks",
                columns: new[] { "DelegatedToUserId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowTaskDelegations_DelegatedById",
                table: "WorkflowTaskDelegations",
                column: "DelegatedById");

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowTaskDelegations_DelegatedToId",
                table: "WorkflowTaskDelegations",
                column: "DelegatedToId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowTaskDelegations_SingleActive",
                table: "WorkflowTaskDelegations",
                column: "WorkflowTaskId",
                unique: true,
                filter: "\"EndedAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowTaskDelegations_WorkflowTaskId_CreatedAt",
                table: "WorkflowTaskDelegations",
                columns: new[] { "WorkflowTaskId", "CreatedAt" });

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_WorkflowTasks_Users_DelegatedToUserId",
                table: "WorkflowTasks");

            migrationBuilder.DropTable(
                name: "WorkflowTaskDelegations");

            migrationBuilder.DropIndex(
                name: "IX_WorkflowTasks_DelegatedToUserId_Status",
                table: "WorkflowTasks");

            migrationBuilder.DropColumn(
                name: "DelegatedToUserId",
                table: "WorkflowTasks");
        }
    }
}
