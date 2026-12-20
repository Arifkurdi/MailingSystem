using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MailingSystem.Infrastructure.Migrations
{
    public partial class RemoveLegacyWorkflowAssignmentRules : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE TEMP TABLE WorkflowAssignmentRulesCheck (
                    HasLegacyVersions INTEGER NOT NULL
                        CONSTRAINT "Remove legacy workflow versions before this migration" CHECK (HasLegacyVersions = 0)
                );

                INSERT INTO WorkflowAssignmentRulesCheck
                SELECT EXISTS (SELECT 1 FROM WorkflowVersions WHERE AssignmentSemanticsVersion <> 2);

                DROP TABLE WorkflowAssignmentRulesCheck;
                ALTER TABLE WorkflowVersions DROP COLUMN AssignmentSemanticsVersion;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AssignmentSemanticsVersion",
                table: "WorkflowVersions",
                type: "INTEGER",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.Sql("UPDATE WorkflowVersions SET AssignmentSemanticsVersion = 2;");
        }
    }
}
