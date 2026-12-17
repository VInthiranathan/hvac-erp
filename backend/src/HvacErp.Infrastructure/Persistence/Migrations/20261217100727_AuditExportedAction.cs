using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HvacErp.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// The audit log also records a client's data export (<c>Exported</c>): the action's check
    /// constraint takes the new value. Widening only, so the previous release keeps working.
    /// </summary>
    public partial class AuditExportedAction : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_audit_entries_action",
                table: "audit_entries");

            migrationBuilder.AddCheckConstraint(
                name: "ck_audit_entries_action",
                table: "audit_entries",
                sql: "action IN ('Created', 'Updated', 'Deleted', 'Exported')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The narrower constraint cannot hold export entries: they go with the rollback.
            migrationBuilder.Sql("DELETE FROM audit_entries WHERE action = 'Exported';");

            migrationBuilder.DropCheckConstraint(
                name: "ck_audit_entries_action",
                table: "audit_entries");

            migrationBuilder.AddCheckConstraint(
                name: "ck_audit_entries_action",
                table: "audit_entries",
                sql: "action IN ('Created', 'Updated', 'Deleted')");
        }
    }
}
