using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HvacErp.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// The catalogue screens (§12): service items can be retired (<c>active</c>, default true), and
    /// each admin list's default order has an index. Additive only.
    /// </summary>
    public partial class CatalogueAdmin : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "active",
                table: "service_items",
                type: "boolean",
                nullable: false,
                // True: existing rows stay offered, and the previous release, which inserts without
                // the column, adds active rows.
                defaultValue: true);

            migrationBuilder.CreateIndex(
                name: "ix_service_items_tenant_id_name_id",
                table: "service_items",
                columns: new[] { "tenant_id", "name", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_product_types_tenant_id_name_id",
                table: "product_types",
                columns: new[] { "tenant_id", "name", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_product_price_lists_tenant_id_description_id",
                table: "product_price_lists",
                columns: new[] { "tenant_id", "description", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_extra_types_tenant_id_sort_order_label_id",
                table: "extra_types",
                columns: new[] { "tenant_id", "sort_order", "label", "id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_service_items_tenant_id_name_id",
                table: "service_items");

            migrationBuilder.DropIndex(
                name: "ix_product_types_tenant_id_name_id",
                table: "product_types");

            migrationBuilder.DropIndex(
                name: "ix_product_price_lists_tenant_id_description_id",
                table: "product_price_lists");

            migrationBuilder.DropIndex(
                name: "ix_extra_types_tenant_id_sort_order_label_id",
                table: "extra_types");

            migrationBuilder.DropColumn(
                name: "active",
                table: "service_items");
        }
    }
}
