using System;
using HaritaGhar.Infrastructure.Persistence.Migrations.SeedData;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HaritaGhar.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMasterData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_tax_rules_rate",
                schema: "taxes",
                table: "tax_rules");

            migrationBuilder.EnsureSchema(
                name: "masterdata");

            migrationBuilder.EnsureSchema(
                name: "commissions");

            migrationBuilder.AddColumn<string>(
                name: "gst_code",
                schema: "locations",
                table: "states",
                type: "character varying(2)",
                maxLength: 2,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_union_territory",
                schema: "locations",
                table: "states",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AlterColumn<string>(
                name: "category",
                schema: "marketplace",
                table: "plant_listings",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30);

            migrationBuilder.AddColumn<Guid>(
                name: "district_id",
                schema: "locations",
                table: "cities",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "care_services",
                schema: "masterdata",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    translations = table.Column<string>(type: "jsonb", nullable: false),
                    item_group = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    image_url = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_care_services", x => x.id);
                    table.UniqueConstraint("ak_care_services_code", x => x.code);
                });

            migrationBuilder.CreateTable(
                name: "commission_rates",
                schema: "commissions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    capability = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    rate_basis_points = table.Column<int>(type: "integer", nullable: false),
                    effective_from_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_commission_rates", x => x.id);
                    table.CheckConstraint("ck_commission_rates_rate", "rate_basis_points BETWEEN 0 AND 10000");
                });

            migrationBuilder.CreateTable(
                name: "crops",
                schema: "masterdata",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    translations = table.Column<string>(type: "jsonb", nullable: false),
                    item_group = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    image_url = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_crops", x => x.id);
                    table.UniqueConstraint("ak_crops_code", x => x.code);
                });

            migrationBuilder.CreateTable(
                name: "districts",
                schema: "locations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    state_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    lgd_code = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_districts", x => x.id);
                    table.ForeignKey(
                        name: "fk_districts_state_state_id",
                        column: x => x.state_id,
                        principalSchema: "locations",
                        principalTable: "states",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "equipment_types",
                schema: "masterdata",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    translations = table.Column<string>(type: "jsonb", nullable: false),
                    item_group = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    image_url = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_equipment_types", x => x.id);
                    table.UniqueConstraint("ak_equipment_types_code", x => x.code);
                });

            migrationBuilder.CreateTable(
                name: "kyc_requirements",
                schema: "partners",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    capability = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    document_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_kyc_requirements", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "land_types",
                schema: "masterdata",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    translations = table.Column<string>(type: "jsonb", nullable: false),
                    item_group = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    image_url = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_land_types", x => x.id);
                    table.UniqueConstraint("ak_land_types_code", x => x.code);
                });

            migrationBuilder.CreateTable(
                name: "plant_categories",
                schema: "masterdata",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    translations = table.Column<string>(type: "jsonb", nullable: false),
                    item_group = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    image_url = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_plant_categories", x => x.id);
                    table.UniqueConstraint("ak_plant_categories_code", x => x.code);
                });

            migrationBuilder.CreateTable(
                name: "reasons",
                schema: "masterdata",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    translations = table.Column<string>(type: "jsonb", nullable: false),
                    item_group = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    image_url = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reasons", x => x.id);
                    table.UniqueConstraint("ak_reasons_code", x => x.code);
                });

            migrationBuilder.CreateTable(
                name: "soil_types",
                schema: "masterdata",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    translations = table.Column<string>(type: "jsonb", nullable: false),
                    item_group = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    image_url = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_soil_types", x => x.id);
                    table.UniqueConstraint("ak_soil_types_code", x => x.code);
                });

            migrationBuilder.CreateTable(
                name: "units",
                schema: "masterdata",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    translations = table.Column<string>(type: "jsonb", nullable: false),
                    item_group = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    image_url = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_units", x => x.id);
                    table.UniqueConstraint("ak_units_code", x => x.code);
                });

            migrationBuilder.CreateTable(
                name: "worker_skills",
                schema: "masterdata",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    translations = table.Column<string>(type: "jsonb", nullable: false),
                    item_group = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    image_url = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_worker_skills", x => x.id);
                    table.UniqueConstraint("ak_worker_skills_code", x => x.code);
                });

            migrationBuilder.CreateTable(
                name: "postal_code_areas",
                schema: "locations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(6)", maxLength: 6, nullable: false),
                    district_id = table.Column<Guid>(type: "uuid", nullable: false),
                    post_offices = table.Column<int>(type: "integer", nullable: false),
                    centre_latitude = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: true),
                    centre_longitude = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_postal_code_areas", x => x.id);
                    table.ForeignKey(
                        name: "fk_postal_code_areas_districts_district_id",
                        column: x => x.district_id,
                        principalSchema: "locations",
                        principalTable: "districts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_tax_rules_rate",
                schema: "taxes",
                table: "tax_rules",
                sql: "rate_basis_points BETWEEN 0 AND 4000");

            migrationBuilder.CreateIndex(
                name: "ix_states_gst_code",
                schema: "locations",
                table: "states",
                column: "gst_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_cities_district_id",
                schema: "locations",
                table: "cities",
                column: "district_id");

            migrationBuilder.CreateIndex(
                name: "ix_commission_rates_capability_effective_from_utc",
                schema: "commissions",
                table: "commission_rates",
                columns: new[] { "capability", "effective_from_utc" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_districts_lgd_code",
                schema: "locations",
                table: "districts",
                column: "lgd_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_districts_state_id_name",
                schema: "locations",
                table: "districts",
                columns: new[] { "state_id", "name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_kyc_requirements_capability_document_type",
                schema: "partners",
                table: "kyc_requirements",
                columns: new[] { "capability", "document_type" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_postal_code_areas_code_district_id",
                schema: "locations",
                table: "postal_code_areas",
                columns: new[] { "code", "district_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_postal_code_areas_district_id",
                schema: "locations",
                table: "postal_code_areas",
                column: "district_id");

            migrationBuilder.AddForeignKey(
                name: "fk_cities_district_district_id",
                schema: "locations",
                table: "cities",
                column: "district_id",
                principalSchema: "locations",
                principalTable: "districts",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // Before the last foreign key, so plants that already exist find their category in place.
            MasterDataSeed.Apply(migrationBuilder);

            migrationBuilder.AddForeignKey(
                name: "fk_plant_listings_plant_categories_category",
                schema: "marketplace",
                table: "plant_listings",
                column: "category",
                principalSchema: "masterdata",
                principalTable: "plant_categories",
                principalColumn: "code",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_cities_district_district_id",
                schema: "locations",
                table: "cities");

            migrationBuilder.DropForeignKey(
                name: "fk_plant_listings_plant_categories_category",
                schema: "marketplace",
                table: "plant_listings");

            migrationBuilder.DropTable(
                name: "care_services",
                schema: "masterdata");

            migrationBuilder.DropTable(
                name: "commission_rates",
                schema: "commissions");

            migrationBuilder.DropTable(
                name: "crops",
                schema: "masterdata");

            migrationBuilder.DropTable(
                name: "equipment_types",
                schema: "masterdata");

            migrationBuilder.DropTable(
                name: "kyc_requirements",
                schema: "partners");

            migrationBuilder.DropTable(
                name: "land_types",
                schema: "masterdata");

            migrationBuilder.DropTable(
                name: "plant_categories",
                schema: "masterdata");

            migrationBuilder.DropTable(
                name: "postal_code_areas",
                schema: "locations");

            migrationBuilder.DropTable(
                name: "reasons",
                schema: "masterdata");

            migrationBuilder.DropTable(
                name: "soil_types",
                schema: "masterdata");

            migrationBuilder.DropTable(
                name: "units",
                schema: "masterdata");

            migrationBuilder.DropTable(
                name: "worker_skills",
                schema: "masterdata");

            migrationBuilder.DropTable(
                name: "districts",
                schema: "locations");

            migrationBuilder.DropCheckConstraint(
                name: "ck_tax_rules_rate",
                schema: "taxes",
                table: "tax_rules");

            migrationBuilder.DropIndex(
                name: "ix_states_gst_code",
                schema: "locations",
                table: "states");

            migrationBuilder.DropIndex(
                name: "ix_cities_district_id",
                schema: "locations",
                table: "cities");

            migrationBuilder.DropColumn(
                name: "gst_code",
                schema: "locations",
                table: "states");

            migrationBuilder.DropColumn(
                name: "is_union_territory",
                schema: "locations",
                table: "states");

            migrationBuilder.DropColumn(
                name: "district_id",
                schema: "locations",
                table: "cities");

            migrationBuilder.AlterColumn<string>(
                name: "category",
                schema: "marketplace",
                table: "plant_listings",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(50)",
                oldMaxLength: 50);

            migrationBuilder.AddCheckConstraint(
                name: "ck_tax_rules_rate",
                schema: "taxes",
                table: "tax_rules",
                sql: "rate_basis_points BETWEEN 0 AND 2800");
        }
    }
}
