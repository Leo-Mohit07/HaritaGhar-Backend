using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HaritaGhar.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddStaffSecurity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Files used to be links to other websites, which we no longer accept. Nothing was live, so the few
            // unreviewed test uploads are simply asked for again.
            migrationBuilder.Sql("""
                UPDATE partners.partner_documents
                SET status = 'Rejected', rejection_reason = 'Please upload this file again.', reviewed_at_utc = now()
                WHERE status = 'Pending';
                """);

            migrationBuilder.DropColumn(
                name: "file_url",
                schema: "partners",
                table: "partner_documents");

            migrationBuilder.EnsureSchema(
                name: "audit");

            migrationBuilder.AddColumn<int>(
                name: "failed_sign_in_count",
                schema: "identity",
                table: "users",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "is_mfa_enabled",
                schema: "identity",
                table: "users",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<long>(
                name: "last_totp_step",
                schema: "identity",
                table: "users",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "locked_until_utc",
                schema: "identity",
                table: "users",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "protected_totp_secret",
                schema: "identity",
                table: "users",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<List<string>>(
                name: "recovery_code_hashes",
                schema: "identity",
                table: "users",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'");

            migrationBuilder.AddColumn<DateTime>(
                name: "sessions_revoked_at_utc",
                schema: "identity",
                table: "users",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "staff_name",
                schema: "identity",
                table: "users",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "staff_role_id",
                schema: "identity",
                table: "users",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "temporary_password_expires_at_utc",
                schema: "identity",
                table: "users",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "name",
                schema: "identity",
                table: "roles",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20);

            migrationBuilder.AddColumn<string>(
                name: "description",
                schema: "identity",
                table: "roles",
                type: "character varying(300)",
                maxLength: 300,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "is_built_in",
                schema: "identity",
                table: "roles",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "review_reason",
                schema: "partners",
                table: "partners",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "content_type",
                schema: "partners",
                table: "partner_documents",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "size_bytes",
                schema: "partners",
                table: "partner_documents",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "entries",
                schema: "audit",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    action = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    subject_id = table.Column<Guid>(type: "uuid", nullable: true),
                    details = table.Column<string>(type: "jsonb", nullable: true),
                    ip_address = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true),
                    occurred_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_entries", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "partner_document_files",
                schema: "partners",
                columns: table => new
                {
                    document_id = table.Column<Guid>(type: "uuid", nullable: false),
                    protected_content = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_partner_document_files", x => x.document_id);
                    table.ForeignKey(
                        name: "fk_partner_document_files_partner_documents_document_id",
                        column: x => x.document_id,
                        principalSchema: "partners",
                        principalTable: "partner_documents",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_users_staff_role_id",
                schema: "identity",
                table: "users",
                column: "staff_role_id");

            migrationBuilder.CreateIndex(
                name: "ix_entries_actor_id_occurred_at_utc",
                schema: "audit",
                table: "entries",
                columns: new[] { "actor_id", "occurred_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_entries_occurred_at_utc",
                schema: "audit",
                table: "entries",
                column: "occurred_at_utc");

            migrationBuilder.CreateIndex(
                name: "ix_entries_subject_id_occurred_at_utc",
                schema: "audit",
                table: "entries",
                columns: new[] { "subject_id", "occurred_at_utc" });

            migrationBuilder.AddForeignKey(
                name: "fk_users_roles_staff_role_id",
                schema: "identity",
                table: "users",
                column: "staff_role_id",
                principalSchema: "identity",
                principalTable: "roles",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // SuperAdmin stopped being a role: it is a kind of account that always has every permission. Other
            // staff keep what they could do through the role with the name of their old account type.
            migrationBuilder.Sql("""
                DELETE FROM identity.roles WHERE name = 'SuperAdmin';
                UPDATE identity.roles SET is_built_in = TRUE, description = 'Everything except the owner''s own decisions.' WHERE name = 'Admin';
                UPDATE identity.users SET staff_role_id = (SELECT id FROM identity.roles WHERE name = 'Admin') WHERE role = 'Admin';
                """);

            // The API never changes an entry, and this makes sure nothing else that uses its login does either.
            migrationBuilder.Sql("""
                CREATE FUNCTION audit.refuse_change() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    RAISE EXCEPTION 'The audit log cannot be changed.';
                END $$;

                CREATE TRIGGER entries_are_append_only
                    BEFORE UPDATE OR DELETE OR TRUNCATE ON audit.entries
                    FOR EACH STATEMENT EXECUTE FUNCTION audit.refuse_change();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_users_roles_staff_role_id",
                schema: "identity",
                table: "users");

            migrationBuilder.DropTable(
                name: "entries",
                schema: "audit");

            migrationBuilder.Sql("DROP FUNCTION audit.refuse_change();");

            migrationBuilder.DropTable(
                name: "partner_document_files",
                schema: "partners");

            migrationBuilder.DropIndex(
                name: "ix_users_staff_role_id",
                schema: "identity",
                table: "users");

            migrationBuilder.DropColumn(
                name: "failed_sign_in_count",
                schema: "identity",
                table: "users");

            migrationBuilder.DropColumn(
                name: "is_mfa_enabled",
                schema: "identity",
                table: "users");

            migrationBuilder.DropColumn(
                name: "last_totp_step",
                schema: "identity",
                table: "users");

            migrationBuilder.DropColumn(
                name: "locked_until_utc",
                schema: "identity",
                table: "users");

            migrationBuilder.DropColumn(
                name: "protected_totp_secret",
                schema: "identity",
                table: "users");

            migrationBuilder.DropColumn(
                name: "recovery_code_hashes",
                schema: "identity",
                table: "users");

            migrationBuilder.DropColumn(
                name: "sessions_revoked_at_utc",
                schema: "identity",
                table: "users");

            migrationBuilder.DropColumn(
                name: "staff_name",
                schema: "identity",
                table: "users");

            migrationBuilder.DropColumn(
                name: "staff_role_id",
                schema: "identity",
                table: "users");

            migrationBuilder.DropColumn(
                name: "temporary_password_expires_at_utc",
                schema: "identity",
                table: "users");

            migrationBuilder.DropColumn(
                name: "description",
                schema: "identity",
                table: "roles");

            migrationBuilder.DropColumn(
                name: "is_built_in",
                schema: "identity",
                table: "roles");

            migrationBuilder.DropColumn(
                name: "review_reason",
                schema: "partners",
                table: "partners");

            migrationBuilder.DropColumn(
                name: "content_type",
                schema: "partners",
                table: "partner_documents");

            migrationBuilder.DropColumn(
                name: "size_bytes",
                schema: "partners",
                table: "partner_documents");

            migrationBuilder.AlterColumn<string>(
                name: "name",
                schema: "identity",
                table: "roles",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(50)",
                oldMaxLength: 50);

            migrationBuilder.AddColumn<string>(
                name: "file_url",
                schema: "partners",
                table: "partner_documents",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: false,
                defaultValue: "");
        }
    }
}
