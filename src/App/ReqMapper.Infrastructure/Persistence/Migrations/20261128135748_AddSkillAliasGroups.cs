using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ReqMapper.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSkillAliasGroups : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SkillAliasGroups",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uuid", nullable: false),
                    CanonicalName = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SkillAliasGroups", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SkillAliasGroupSkills",
                columns: table => new
                {
                    SkillAliasGroupId = table.Column<Guid>(type: "uuid", nullable: false),
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DisplayName = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Key = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Position = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SkillAliasGroupSkills", x => new { x.SkillAliasGroupId, x.Id });
                    table.ForeignKey(
                        name: "FK_SkillAliasGroupSkills_SkillAliasGroups_SkillAliasGroupId",
                        column: x => x.SkillAliasGroupId,
                        principalTable: "SkillAliasGroups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SkillAliasGroups_OwnerId",
                table: "SkillAliasGroups",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_SkillAliasGroupSkills_SkillAliasGroupId_Key",
                table: "SkillAliasGroupSkills",
                columns: new[] { "SkillAliasGroupId", "Key" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SkillAliasGroupSkills");

            migrationBuilder.DropTable(
                name: "SkillAliasGroups");
        }
    }
}
