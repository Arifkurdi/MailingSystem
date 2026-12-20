using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MailingSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkflowRoleAssignments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_WorkflowTask_Assignment",
                table: "WorkflowTasks");

            migrationBuilder.AddColumn<int>(
                name: "AssignmentSemanticsVersion",
                table: "WorkflowVersions",
                type: "INTEGER",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<Guid>(
                name: "AssignedRoleId",
                table: "WorkflowTasks",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowTasks_AssignedRoleId",
                table: "WorkflowTasks",
                column: "AssignedRoleId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowTasks_AssignedUnitId_AssignedRoleId_Status",
                table: "WorkflowTasks",
                columns: new[] { "AssignedUnitId", "AssignedRoleId", "Status" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_WorkflowTask_Assignment",
                table: "WorkflowTasks",
                sql: "(\"AssignedUserId\" IS NOT NULL AND \"AssignedUnitId\" IS NULL AND \"AssignedRoleId\" IS NULL)\nOR\n(\"AssignedUserId\" IS NULL AND \"AssignedUnitId\" IS NOT NULL AND \"AssignedRoleId\" IS NULL)\nOR\n(\"AssignedUnitId\" IS NOT NULL AND \"AssignedRoleId\" IS NOT NULL)");

            migrationBuilder.AddForeignKey(
                name: "FK_WorkflowTasks_Roles_AssignedRoleId",
                table: "WorkflowTasks",
                column: "AssignedRoleId",
                principalTable: "Roles",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_WorkflowTasks_Roles_AssignedRoleId",
                table: "WorkflowTasks");

            migrationBuilder.DropIndex(
                name: "IX_WorkflowTasks_AssignedRoleId",
                table: "WorkflowTasks");

            migrationBuilder.DropIndex(
                name: "IX_WorkflowTasks_AssignedUnitId_AssignedRoleId_Status",
                table: "WorkflowTasks");

            migrationBuilder.DropCheckConstraint(
                name: "CK_WorkflowTask_Assignment",
                table: "WorkflowTasks");

            migrationBuilder.DropColumn(
                name: "AssignmentSemanticsVersion",
                table: "WorkflowVersions");

            migrationBuilder.DropColumn(
                name: "AssignedRoleId",
                table: "WorkflowTasks");

            migrationBuilder.AddCheckConstraint(
                name: "CK_WorkflowTask_Assignment",
                table: "WorkflowTasks",
                sql: "(\"AssignedUserId\" IS NOT NULL AND \"AssignedUnitId\" IS NULL)\nOR\n(\"AssignedUserId\" IS NULL AND \"AssignedUnitId\" IS NOT NULL)");
        }
    }
}
