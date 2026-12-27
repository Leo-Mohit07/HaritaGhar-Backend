using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HaritaGhar.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LimitUnpaidOrdersAndLinkItems : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "ix_orders_one_unpaid_per_seller",
                schema: "marketplace",
                table: "orders",
                columns: new[] { "customer_id", "partner_id" },
                unique: true,
                filter: "status = 'AwaitingPayment'");

            migrationBuilder.CreateIndex(
                name: "ix_order_items_plant_id",
                schema: "marketplace",
                table: "order_items",
                column: "plant_id");

            migrationBuilder.AddForeignKey(
                name: "fk_order_items_plant_listing_plant_id",
                schema: "marketplace",
                table: "order_items",
                column: "plant_id",
                principalSchema: "marketplace",
                principalTable: "plant_listings",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_order_items_plant_listing_plant_id",
                schema: "marketplace",
                table: "order_items");

            migrationBuilder.DropIndex(
                name: "ix_orders_one_unpaid_per_seller",
                schema: "marketplace",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "ix_order_items_plant_id",
                schema: "marketplace",
                table: "order_items");
        }
    }
}
