using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HvacErp.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Installers, operators and client sources can be retired: an <c>active</c> flag, true for every
    /// existing row and, as the column default, for rows the previous release inserts without it.
    /// Plus the index of each admin list's default order.
    /// </summary>
    public partial class ReferenceListsActive : Migration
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

            migrationBuilder.CreateIndex(
                name: "ix_operators_tenant_id_name_id",
                table: "operators",
                columns: new[] { "tenant_id", "name", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_installers_tenant_id_name_id",
                table: "installers",
                columns: new[] { "tenant_id", "name", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_client_sources_tenant_id_description_id",
                table: "client_sources",
                columns: new[] { "tenant_id", "description", "id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_operators_tenant_id_name_id",
                table: "operators");

            migrationBuilder.DropIndex(
                name: "ix_installers_tenant_id_name_id",
                table: "installers");

            migrationBuilder.DropIndex(
                name: "ix_client_sources_tenant_id_description_id",
                table: "client_sources");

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
