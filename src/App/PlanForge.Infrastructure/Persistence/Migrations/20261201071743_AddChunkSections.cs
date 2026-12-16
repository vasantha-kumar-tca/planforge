using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PlanForge.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddChunkSections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Sections",
                table: "DocumentChunks",
                type: "jsonb",
                nullable: false,
                defaultValueSql: "'[]'::jsonb");

            migrationBuilder.CreateIndex(
                name: "IX_PlanningRuns_ProjectId",
                table: "PlanningRuns",
                column: "ProjectId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PlanningRuns_ProjectId",
                table: "PlanningRuns");

            migrationBuilder.DropColumn(
                name: "Sections",
                table: "DocumentChunks");
        }
    }
}
