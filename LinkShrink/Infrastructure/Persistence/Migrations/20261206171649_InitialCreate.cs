using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LinkShrink.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "url_mappings",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false),
                    short_code = table.Column<string>(type: "varchar(11)", maxLength: 11, nullable: false, collation: "C"),
                    long_url = table.Column<string>(type: "text", nullable: false),
                    long_url_hash = table.Column<byte[]>(type: "bytea", nullable: false),
                    user_id = table.Column<string>(type: "varchar(256)", maxLength: 256, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    click_count = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    is_disabled = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_url_mappings", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_urls_expires",
                table: "url_mappings",
                column: "expires_at",
                filter: "expires_at IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_urls_user_id",
                table: "url_mappings",
                columns: new[] { "user_id", "id" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ux_url_mappings_active_user_hash",
                table: "url_mappings",
                columns: new[] { "user_id", "long_url_hash" },
                unique: true,
                filter: "is_disabled = false");

            migrationBuilder.CreateIndex(
                name: "ux_url_mappings_short_code",
                table: "url_mappings",
                column: "short_code",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "url_mappings");
        }
    }
}
