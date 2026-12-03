using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ReqMapper.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPlanPinsAndCommentary : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AppliedSuggestionId",
                table: "PlanVersions",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Commentary",
                table: "PlanVersions",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PinChanges",
                table: "PlanVersions",
                type: "jsonb",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AppliedSuggestionId",
                table: "PlanVersions");

            migrationBuilder.DropColumn(
                name: "Commentary",
                table: "PlanVersions");

            migrationBuilder.DropColumn(
                name: "PinChanges",
                table: "PlanVersions");
        }
    }
}
