using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LinkShrink.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAuthUsersAndUuidOwner : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Clear prototype non-UUID rows before converting user_id to uuid FK.
            migrationBuilder.Sql("DELETE FROM url_mappings;");
            migrationBuilder.Sql(
                "ALTER TABLE url_mappings ALTER COLUMN user_id TYPE uuid USING user_id::uuid;");

            migrationBuilder.CreateTable(
                name: "users",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    email = table.Column<string>(type: "varchar(320)", maxLength: 320, nullable: false),
                    password_hash = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_users", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ux_users_email",
                table: "users",
                column: "email",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_url_mappings_users_user_id",
                table: "url_mappings",
                column: "user_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_url_mappings_users_user_id",
                table: "url_mappings");

            migrationBuilder.DropTable(
                name: "users");

            migrationBuilder.Sql(
                "ALTER TABLE url_mappings ALTER COLUMN user_id TYPE varchar(256) USING user_id::varchar(256);");
        }
    }
}
