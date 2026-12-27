using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HaritaGhar.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPlantMarketplace : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "marketplace");

            migrationBuilder.CreateTable(
                name: "orders",
                schema: "marketplace",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    request_id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    customer_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    customer_phone = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    partner_id = table.Column<Guid>(type: "uuid", nullable: false),
                    seller_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    total_in_paise = table.Column<long>(type: "bigint", nullable: false),
                    total_tax_in_paise = table.Column<long>(type: "bigint", nullable: false),
                    placed_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    payment_due_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    confirmed_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    delivery_city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    delivery_landmark = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true),
                    delivery_latitude = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: false),
                    delivery_line1 = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    delivery_line2 = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true),
                    delivery_longitude = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: false),
                    delivery_postal_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_orders", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "plant_listings",
                schema: "marketplace",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    partner_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    scientific_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    description = table.Column<string>(type: "character varying(3000)", maxLength: 3000, nullable: false),
                    category = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    sunlight = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    watering = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    tax_rule_id = table.Column<Guid>(type: "uuid", nullable: true),
                    stock_quantity = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    photo_urls = table.Column<string[]>(type: "text[]", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    price_in_paise = table.Column<long>(type: "bigint", nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_plant_listings", x => x.id);
                    table.CheckConstraint("ck_plant_listings_stock", "stock_quantity >= 0");
                });

            migrationBuilder.CreateTable(
                name: "order_items",
                schema: "marketplace",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    plant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    plant_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    photo_url = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    unit_price_in_paise = table.Column<long>(type: "bigint", nullable: false),
                    quantity = table.Column<int>(type: "integer", nullable: false),
                    line_total_in_paise = table.Column<long>(type: "bigint", nullable: false),
                    hsn_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    tax_rate_basis_points = table.Column<int>(type: "integer", nullable: false),
                    taxable_value_in_paise = table.Column<long>(type: "bigint", nullable: false),
                    cgst_in_paise = table.Column<long>(type: "bigint", nullable: false),
                    sgst_in_paise = table.Column<long>(type: "bigint", nullable: false),
                    igst_in_paise = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_order_items", x => x.id);
                    table.ForeignKey(
                        name: "fk_order_items_orders_order_id",
                        column: x => x.order_id,
                        principalSchema: "marketplace",
                        principalTable: "orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_order_items_order_id",
                schema: "marketplace",
                table: "order_items",
                column: "order_id");

            migrationBuilder.CreateIndex(
                name: "ix_orders_awaiting_payment",
                schema: "marketplace",
                table: "orders",
                column: "payment_due_at_utc",
                filter: "status = 'AwaitingPayment'");

            migrationBuilder.CreateIndex(
                name: "ix_orders_customer_id_placed_at_utc",
                schema: "marketplace",
                table: "orders",
                columns: new[] { "customer_id", "placed_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_orders_customer_id_request_id",
                schema: "marketplace",
                table: "orders",
                columns: new[] { "customer_id", "request_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_orders_order_number",
                schema: "marketplace",
                table: "orders",
                column: "order_number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_orders_partner_id_placed_at_utc",
                schema: "marketplace",
                table: "orders",
                columns: new[] { "partner_id", "placed_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_plant_listings_browse",
                schema: "marketplace",
                table: "plant_listings",
                columns: new[] { "category", "created_at_utc" },
                filter: "status = 'Published'");

            migrationBuilder.CreateIndex(
                name: "ix_plant_listings_partner_id_status",
                schema: "marketplace",
                table: "plant_listings",
                columns: new[] { "partner_id", "status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "order_items",
                schema: "marketplace");

            migrationBuilder.DropTable(
                name: "plant_listings",
                schema: "marketplace");

            migrationBuilder.DropTable(
                name: "orders",
                schema: "marketplace");
        }
    }
}
