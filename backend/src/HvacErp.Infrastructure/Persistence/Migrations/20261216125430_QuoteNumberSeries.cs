using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HvacErp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class QuoteNumberSeries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "last_quote_number",
                table: "stores",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // Each store's counter starts at its highest number on file, so from now on a deleted
            // quote's number is never handed out again (the numbering also takes the higher of the
            // two, so a store missed here still cannot collide).
            migrationBuilder.Sql("""
                UPDATE stores s
                SET last_quote_number = coalesce((SELECT max(q.number) FROM quotes q WHERE q.store_id = s.id), 0);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "last_quote_number",
                table: "stores");
        }
    }
}
