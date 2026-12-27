using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HaritaGhar.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AllowBuyingAndSelling : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string[]>(
                name: "roles",
                schema: "identity",
                table: "users",
                type: "text[]",
                nullable: false,
                defaultValue: new string[0]);

            // Existing accounts keep exactly the role they have. The old column goes only after it was copied.
            migrationBuilder.Sql("UPDATE identity.users SET roles = ARRAY[role]::text[];");

            migrationBuilder.DropColumn(
                name: "role",
                schema: "identity",
                table: "users");

            migrationBuilder.AddCheckConstraint(
                name: "ck_users_roles",
                schema: "identity",
                table: "users",
                sql: "cardinality(roles) > 0 AND (roles <@ ARRAY['Customer','Partner']::text[] OR (cardinality(roles) = 1 AND roles <@ ARRAY['Admin','SuperAdmin']::text[]))");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_users_roles",
                schema: "identity",
                table: "users");

            migrationBuilder.AddColumn<string>(
                name: "role",
                schema: "identity",
                table: "users",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            // The old model has room for one role only. Partner wins, because losing it would lock a seller out of
            // their open orders and payouts.
            migrationBuilder.Sql("UPDATE identity.users SET role = CASE WHEN 'Partner' = ANY(roles) THEN 'Partner' ELSE roles[1] END;");

            migrationBuilder.DropColumn(
                name: "roles",
                schema: "identity",
                table: "users");
        }
    }
}
