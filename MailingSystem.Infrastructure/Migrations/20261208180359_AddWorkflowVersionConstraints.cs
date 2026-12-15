using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MailingSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkflowVersionConstraints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_WorkflowVersions_SingleDraft",
                table: "WorkflowVersions",
                column: "WorkflowDefinitionId",
                unique: true,
                filter: "\"Status\" = 0");

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowVersions_SinglePublished",
                table: "WorkflowVersions",
                column: "WorkflowDefinitionId",
                unique: true,
                filter: "\"Status\" = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WorkflowVersions_SingleDraft",
                table: "WorkflowVersions");

            migrationBuilder.DropIndex(
                name: "IX_WorkflowVersions_SinglePublished",
                table: "WorkflowVersions");
        }
    }
}
