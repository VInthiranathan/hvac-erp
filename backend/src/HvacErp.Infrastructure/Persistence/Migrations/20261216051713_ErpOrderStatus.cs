using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HvacErp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ErpOrderStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "invoice_number",
                table: "mock_erp_orders",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            // Orders the mock received before it had states are open.
            migrationBuilder.AddColumn<string>(
                name: "status",
                table: "mock_erp_orders",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Open");

            migrationBuilder.AddColumn<DateTime>(
                name: "status_changed_at",
                table: "mock_erp_orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "erp_checked_at",
                table: "erp_order_exports",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "erp_state",
                table: "erp_order_exports",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "erp_state_changed_at",
                table: "erp_order_exports",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "erp_state_label",
                table: "erp_order_exports",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "invoice_number",
                table: "erp_order_exports",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_erp_order_exports_status_erp_checked_at",
                table: "erp_order_exports",
                columns: new[] { "status", "erp_checked_at" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_erp_order_exports_erp_state",
                table: "erp_order_exports",
                sql: "erp_state IS NULL OR erp_state IN ('Open', 'InProgress', 'Fulfilled', 'Invoiced', 'Cancelled')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_erp_order_exports_status_erp_checked_at",
                table: "erp_order_exports");

            migrationBuilder.DropCheckConstraint(
                name: "ck_erp_order_exports_erp_state",
                table: "erp_order_exports");

            migrationBuilder.DropColumn(
                name: "invoice_number",
                table: "mock_erp_orders");

            migrationBuilder.DropColumn(
                name: "status",
                table: "mock_erp_orders");

            migrationBuilder.DropColumn(
                name: "status_changed_at",
                table: "mock_erp_orders");

            migrationBuilder.DropColumn(
                name: "erp_checked_at",
                table: "erp_order_exports");

            migrationBuilder.DropColumn(
                name: "erp_state",
                table: "erp_order_exports");

            migrationBuilder.DropColumn(
                name: "erp_state_changed_at",
                table: "erp_order_exports");

            migrationBuilder.DropColumn(
                name: "erp_state_label",
                table: "erp_order_exports");

            migrationBuilder.DropColumn(
                name: "invoice_number",
                table: "erp_order_exports");
        }
    }
}
