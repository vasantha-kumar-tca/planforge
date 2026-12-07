using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ReqMapper.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPlanVersionRestoredFrom : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "RestoredFrom",
                table: "PlanVersions",
                type: "jsonb",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RestoredFrom",
                table: "PlanVersions");
        }
    }
}
