using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ReqMapper.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPlanVersionWhatIfChanges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "WhatIfChanges",
                table: "PlanVersions",
                type: "jsonb",
                nullable: false,
                defaultValueSql: "'[]'::jsonb");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "WhatIfChanges",
                table: "PlanVersions");
        }
    }
}
