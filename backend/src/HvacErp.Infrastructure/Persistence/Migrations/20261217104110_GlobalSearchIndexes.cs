using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HvacErp.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Trigram indexes for the toolbar search (and the client list's search): <c>lower(column) LIKE
    /// '%term%'</c> is a sequential scan without them. <c>pg_trgm</c> goes into the <c>extensions</c>
    /// schema where one exists (Supabase), else the default; the operator class is named with the schema
    /// the extension is actually in, so an extension enabled earlier anywhere is reused. Not in the EF
    /// model: EF cannot express an expression index with an operator class.
    /// </summary>
    public partial class GlobalSearchIndexes : Migration
    {
        private static readonly (string Name, string Table, string Column)[] Indexes =
        [
            ("ix_clients_full_name_trgm", "clients", "full_name"),
            ("ix_clients_code_trgm", "clients", "code"),
            ("ix_clients_phone_trgm", "clients", "phone"),
            ("ix_clients_mobile_trgm", "clients", "mobile"),
            ("ix_clients_tax_code_trgm", "clients", "tax_code"),
            ("ix_repairs_description_trgm", "repairs", "description"),
        ];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            var creates = string.Join("\n", Indexes.Select(i =>
                $"    EXECUTE format('CREATE INDEX IF NOT EXISTS {i.Name} ON {i.Table} USING gin (lower({i.Column}) %I.gin_trgm_ops)', trgm_schema);"));
            migrationBuilder.Sql($"""
                DO $$
                DECLARE trgm_schema name;
                BEGIN
                    IF NOT EXISTS (SELECT 1 FROM pg_extension WHERE extname = 'pg_trgm') THEN
                        IF EXISTS (SELECT 1 FROM pg_namespace WHERE nspname = 'extensions') THEN
                            CREATE EXTENSION pg_trgm WITH SCHEMA extensions;
                        ELSE
                            CREATE EXTENSION pg_trgm;
                        END IF;
                    END IF;
                    SELECT n.nspname INTO trgm_schema
                    FROM pg_extension e JOIN pg_namespace n ON n.oid = e.extnamespace
                    WHERE e.extname = 'pg_trgm';
                {creates}
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The extension stays: something else may use it, and dropping it buys nothing.
            foreach (var index in Indexes)
            {
                migrationBuilder.Sql($"DROP INDEX IF EXISTS {index.Name};");
            }
        }
    }
}
