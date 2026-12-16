using System;
using System.Text;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;
using static HvacErp.Infrastructure.Persistence.Migrations.RowLevelSecuritySql;

#nullable disable

namespace HvacErp.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Per-company settings: <c>tenant_brandings</c>, a company's own look after sign-in, and
    /// <c>tenant_erp_connections</c>, how a company reaches its ERP (API key encrypted by the API). Both
    /// are tenant-owned with row-level security; the connection table has no policy at all, so the Data
    /// API never sees it — only the API reads it.
    /// </summary>
    public partial class TenantSettings : Migration
    {
        /// <summary>A company's settings its members read and its Admin writes.</summary>
        internal static readonly string[] CatalogueTables = ["tenant_brandings"];

        /// <summary>Tenant-owned tables reached only by the API: row-level security on, no policy.</summary>
        internal static readonly string[] ServerOnlyTables = ["tenant_erp_connections"];

        /// <summary>The tables this migration creates; all get row-level security (checked by the test suite).</summary>
        internal static string[] SecuredTables => [.. CatalogueTables, .. ServerOnlyTables];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "tenant_brandings",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    tenant_id = table.Column<int>(type: "integer", nullable: false),
                    primary_seed = table.Column<string>(type: "character varying(9)", maxLength: 9, nullable: false),
                    tertiary_seed = table.Column<string>(type: "character varying(9)", maxLength: 9, nullable: false),
                    neutral_seed = table.Column<string>(type: "character varying(9)", maxLength: 9, nullable: false),
                    portal_title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    logo_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    logo_dark_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    favicon_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_by = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tenant_brandings", x => x.id);
                    table.ForeignKey(
                        name: "fk_tenant_brandings_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "tenant_erp_connections",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    tenant_id = table.Column<int>(type: "integer", nullable: false),
                    provider = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    enabled = table.Column<bool>(type: "boolean", nullable: false),
                    base_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    api_key_header = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    api_key_protected = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_by = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tenant_erp_connections", x => x.id);
                    table.ForeignKey(
                        name: "fk_tenant_erp_connections_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_tenant_brandings_tenant_id",
                table: "tenant_brandings",
                column: "tenant_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_tenant_erp_connections_tenant_id",
                table: "tenant_erp_connections",
                column: "tenant_id",
                unique: true);

            foreach (var table in SecuredTables)
            {
                migrationBuilder.Sql(EnableFor(table));
            }

            var policies = new StringBuilder();
            foreach (var table in CatalogueTables)
            {
                TenancySql.AppendPolicies(policies, table, TenantPolicyShape.Catalogue);
            }
            // Belt and braces for the secrets table: no grant either, on top of no policy.
            foreach (var table in ServerOnlyTables)
            {
                policies.AppendLine($"""REVOKE ALL ON public."{table}" FROM anon, authenticated;""");
            }
            migrationBuilder.Sql(OnSupabaseOnly(policies.ToString()));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "tenant_brandings");

            migrationBuilder.DropTable(
                name: "tenant_erp_connections");
        }
    }
}
