using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MailingSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddMailWorkflowSelection : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // SQLite can add this nullable column and its foreign key together without rebuilding Mails.
            migrationBuilder.Sql("""
                ALTER TABLE "Mails" ADD COLUMN "SelectedWorkflowVersionId" TEXT NULL
                    CONSTRAINT "FK_Mails_WorkflowVersions_SelectedWorkflowVersionId"
                    REFERENCES "WorkflowVersions" ("Id") ON DELETE RESTRICT;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Mails_SelectedWorkflowVersionId",
                table: "Mails",
                column: "SelectedWorkflowVersionId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Mails_WorkflowVersions_SelectedWorkflowVersionId",
                table: "Mails");

            migrationBuilder.DropIndex(
                name: "IX_Mails_SelectedWorkflowVersionId",
                table: "Mails");

            migrationBuilder.DropColumn(
                name: "SelectedWorkflowVersionId",
                table: "Mails");
        }
    }
}
