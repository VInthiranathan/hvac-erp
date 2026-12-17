using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HvacErp.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// <c>active</c> on installers, operators and client sources (§12): an inactive one stays on the
    /// records that name it and is no longer offered. Every existing row starts active, and the column
    /// keeps <c>DEFAULT true</c> so the previous release, which does not know it, still inserts active
    /// rows.
    /// </summary>
    public partial class ReferenceDataActiveFlags : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "active",
                table: "operators",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "active",
                table: "installers",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "active",
                table: "client_sources",
                type: "boolean",
                nullable: false,
                defaultValue: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "active",
                table: "operators");

            migrationBuilder.DropColumn(
                name: "active",
                table: "installers");

            migrationBuilder.DropColumn(
                name: "active",
                table: "client_sources");
        }
    }
}
