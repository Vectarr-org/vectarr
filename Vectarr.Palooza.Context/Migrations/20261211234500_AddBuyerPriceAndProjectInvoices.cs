using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vectarr.Palooza.Context.Migrations
{
    /// <inheritdoc />
    [Microsoft.EntityFrameworkCore.Infrastructure.DbContext(typeof(VectarrPostgresDBContext))]
    [Migration("20261211234500_AddBuyerPriceAndProjectInvoices")]
    public class AddBuyerPriceAndProjectInvoices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "BuyerAmount",
                table: "Quote.BuyerProjectBids",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "MarkupPercent",
                table: "Quote.BuyerProjectBids",
                type: "numeric(6,2)",
                precision: 6,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "DeclineReason",
                table: "Quote.BuyerProjectBids",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeclinedAt",
                table: "Quote.BuyerProjectBids",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "BuyerAmount",
                table: "Quote.BuyerProjectBidLotAmounts",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "DeclineReason",
                table: "Quote.BidLotReceivedBids",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeclinedAt",
                table: "Quote.BidLotReceivedBids",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "AmountDue",
                table: "Quote.BuyerProjectOrders",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "PaymentStatus",
                table: "Quote.BuyerProjectOrders",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "awaitingPayment");

            migrationBuilder.AddColumn<string>(
                name: "PaymentMethod",
                table: "Quote.BuyerProjectOrders",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PaymentReference",
                table: "Quote.BuyerProjectOrders",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PaymentAmount",
                table: "Quote.BuyerProjectOrders",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PaidByIdentityId",
                table: "Quote.BuyerProjectOrders",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PaidAt",
                table: "Quote.BuyerProjectOrders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "StartNoticeSentAt",
                table: "Quote.BuyerProjectOrders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "StripeInvoiceId",
                table: "Quote.BuyerProjectOrders",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "StripeInvoiceStatus",
                table: "Quote.BuyerProjectOrders",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "HostedInvoiceUrl",
                table: "Quote.BuyerProjectOrders",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PaymentFailureNote",
                table: "Quote.BuyerProjectOrders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ShopAmount",
                table: "Quote.BuyerProjectOrderLines",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "MarkupPercent",
                table: "Quote.BuyerProjectOrderLines",
                type: "numeric(6,2)",
                precision: 6,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "BuyerAmount",
                table: "Quote.BuyerProjectOrderLines",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "Quote.ProcessedStripeEvents",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    EventId = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    EventType = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModified = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsRemoved = table.Column<bool>(type: "boolean", nullable: false),
                    IsHidden = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Quote.ProcessedStripeEvents", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Quote.ProcessedStripeEvents_EventId",
                table: "Quote.ProcessedStripeEvents",
                column: "EventId",
                unique: true);

            // Rows saved before this migration stored the shop price in Amount.
            // The default percent at the time of this migration is 30. New bids use BuyerMarkup:Percent.
            migrationBuilder.Sql("""
                UPDATE "Quote.BuyerProjectBids"
                SET "MarkupPercent" = 30,
                    "BuyerAmount" = ROUND("Amount" * 1.30, 2);
                """);

            migrationBuilder.Sql("""
                UPDATE "Quote.BuyerProjectBidLotAmounts"
                SET "BuyerAmount" = ROUND("Amount" * 1.30, 2);
                """);

            migrationBuilder.Sql("""
                UPDATE "Quote.BidLotReceivedBids"
                SET "UnitCost" = "Amount",
                    "MarkupPercent" = 30,
                    "Amount" = ROUND("Amount" * 1.30, 2)
                WHERE "UnitCost" IS NULL
                  AND "MarkupPercent" IS NULL
                  AND "Amount" IS NOT NULL;
                """);

            migrationBuilder.Sql("""
                UPDATE "Quote.BuyerProjectOrders"
                SET "AmountDue" = "Total",
                    "PaymentStatus" = 'awaitingPayment',
                    "Status" = 'awaitingPayment'
                WHERE "PaymentStatus" = 'awaitingPayment';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "Quote.ProcessedStripeEvents");

            migrationBuilder.Sql("""
                UPDATE "Quote.BidLotReceivedBids"
                SET "Amount" = "UnitCost"
                WHERE "UnitCost" IS NOT NULL AND "MarkupPercent" = 30;
                """);

            migrationBuilder.DropColumn(name: "BuyerAmount", table: "Quote.BuyerProjectBids");
            migrationBuilder.DropColumn(name: "MarkupPercent", table: "Quote.BuyerProjectBids");
            migrationBuilder.DropColumn(name: "DeclineReason", table: "Quote.BuyerProjectBids");
            migrationBuilder.DropColumn(name: "DeclinedAt", table: "Quote.BuyerProjectBids");
            migrationBuilder.DropColumn(name: "BuyerAmount", table: "Quote.BuyerProjectBidLotAmounts");
            migrationBuilder.DropColumn(name: "DeclineReason", table: "Quote.BidLotReceivedBids");
            migrationBuilder.DropColumn(name: "DeclinedAt", table: "Quote.BidLotReceivedBids");
            migrationBuilder.DropColumn(name: "AmountDue", table: "Quote.BuyerProjectOrders");
            migrationBuilder.DropColumn(name: "PaymentStatus", table: "Quote.BuyerProjectOrders");
            migrationBuilder.DropColumn(name: "PaymentMethod", table: "Quote.BuyerProjectOrders");
            migrationBuilder.DropColumn(name: "PaymentReference", table: "Quote.BuyerProjectOrders");
            migrationBuilder.DropColumn(name: "PaymentAmount", table: "Quote.BuyerProjectOrders");
            migrationBuilder.DropColumn(name: "PaidByIdentityId", table: "Quote.BuyerProjectOrders");
            migrationBuilder.DropColumn(name: "PaidAt", table: "Quote.BuyerProjectOrders");
            migrationBuilder.DropColumn(name: "StartNoticeSentAt", table: "Quote.BuyerProjectOrders");
            migrationBuilder.DropColumn(name: "StripeInvoiceId", table: "Quote.BuyerProjectOrders");
            migrationBuilder.DropColumn(name: "StripeInvoiceStatus", table: "Quote.BuyerProjectOrders");
            migrationBuilder.DropColumn(name: "HostedInvoiceUrl", table: "Quote.BuyerProjectOrders");
            migrationBuilder.DropColumn(name: "PaymentFailureNote", table: "Quote.BuyerProjectOrders");
            migrationBuilder.DropColumn(name: "ShopAmount", table: "Quote.BuyerProjectOrderLines");
            migrationBuilder.DropColumn(name: "MarkupPercent", table: "Quote.BuyerProjectOrderLines");
            migrationBuilder.DropColumn(name: "BuyerAmount", table: "Quote.BuyerProjectOrderLines");
        }
    }
}
