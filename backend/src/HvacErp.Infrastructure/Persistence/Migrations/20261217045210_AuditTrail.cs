using System;
using System.Text;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;
using static HvacErp.Infrastructure.Persistence.Migrations.RowLevelSecuritySql;

#nullable disable

namespace HvacErp.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// The audit trail: <c>audit_entries</c>, one row per change to an audited row (who, when, which
    /// row, the changed columns as <c>jsonb</c>). Tenant-owned. Through the Data API the company's
    /// Admin reads it and nobody writes it; a trigger refuses to change or delete a row for everyone,
    /// the API included.
    /// </summary>
    public partial class AuditTrail : Migration
    {
        /// <summary>Written by the API for a tenant, read by the tenant's Admin.</summary>
        internal static readonly string[] AdminReadTables = ["audit_entries"];

        /// <summary>The tables this migration creates; all get row-level security (checked by the test suite).</summary>
        internal static string[] SecuredTables => [.. AdminReadTables];

        // Plain Postgres too (local, CI): append-only does not depend on Supabase.
        private const string CreateAppendOnlyTrigger = """
            CREATE SCHEMA IF NOT EXISTS app_private;
            CREATE OR REPLACE FUNCTION app_private.refuse_audit_change() RETURNS trigger
                LANGUAGE plpgsql SET search_path = ''
            AS $fn$
            BEGIN
                RAISE EXCEPTION 'audit entries are append-only: % is not allowed', TG_OP;
            END
            $fn$;
            REVOKE ALL ON FUNCTION app_private.refuse_audit_change() FROM PUBLIC;
            CREATE TRIGGER audit_entries_append_only
                BEFORE UPDATE OR DELETE ON public.audit_entries
                FOR EACH ROW EXECUTE FUNCTION app_private.refuse_audit_change();
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "audit_entries",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    tenant_id = table.Column<int>(type: "integer", nullable: false),
                    at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    user_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    entity_type = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    entity_id = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    action = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    changes = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_audit_entries", x => x.id);
                    table.CheckConstraint("ck_audit_entries_action", "action IN ('Created', 'Updated', 'Deleted', 'Exported')");
                    table.ForeignKey(
                        name: "fk_audit_entries_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_audit_entries_tenant_id_at_id",
                table: "audit_entries",
                columns: new[] { "tenant_id", "at", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_audit_entries_tenant_id_entity_type_entity_id_id",
                table: "audit_entries",
                columns: new[] { "tenant_id", "entity_type", "entity_id", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_audit_entries_tenant_id_user_id_at",
                table: "audit_entries",
                columns: new[] { "tenant_id", "user_id", "at" });

            migrationBuilder.Sql(CreateAppendOnlyTrigger);
            foreach (var table in SecuredTables)
            {
                migrationBuilder.Sql(EnableFor(table));
            }

            var policies = new StringBuilder();
            foreach (var table in AdminReadTables)
            {
                TenancySql.AppendPolicies(policies, table, TenantPolicyShape.AdminReadOnly);
            }
            migrationBuilder.Sql(OnSupabaseOnly(policies.ToString()));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "audit_entries");

            migrationBuilder.Sql("DROP FUNCTION IF EXISTS app_private.refuse_audit_change();");
        }
    }
}
