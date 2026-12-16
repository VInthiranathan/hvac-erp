using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HvacErp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ListIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "ix_scheduled_installations_tenant_id_date_id",
                table: "scheduled_installations",
                columns: new[] { "tenant_id", "date", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_repairs_tenant_id_inserted_at_id",
                table: "repairs",
                columns: new[] { "tenant_id", "inserted_at", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_quotes_tenant_id_created_at_id",
                table: "quotes",
                columns: new[] { "tenant_id", "created_at", "id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_scheduled_installations_tenant_id_date_id",
                table: "scheduled_installations");

            migrationBuilder.DropIndex(
                name: "ix_repairs_tenant_id_inserted_at_id",
                table: "repairs");

            migrationBuilder.DropIndex(
                name: "ix_quotes_tenant_id_created_at_id",
                table: "quotes");
        }
    }
}
