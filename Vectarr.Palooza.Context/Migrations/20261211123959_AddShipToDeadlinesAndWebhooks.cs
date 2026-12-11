using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Vectarr.Palooza.Context.Migrations
{
    /// <inheritdoc />
    public partial class AddShipToDeadlinesAndWebhooks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "BidDeadlineUtc",
                table: "Quote.BidLots",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeadlineNotifiedAt",
                table: "Quote.BidLots",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "BidDeadlineUtc",
                table: "Quote.BidLotParts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "BidDeadlineUtc",
                table: "Job.Jobs",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ShipToCity",
                table: "Job.Jobs",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ShipToCountry",
                table: "Job.Jobs",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ShipToPostalCode",
                table: "Job.Jobs",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ShipToState",
                table: "Job.Jobs",
                type: "text",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Identity.BuyerWebhooks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PublicId = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerIdentityId = table.Column<int>(type: "integer", nullable: false),
                    BuyerApiKeyId = table.Column<int>(type: "integer", nullable: true),
                    Url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    SigningSecret = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModified = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsRemoved = table.Column<bool>(type: "boolean", nullable: false),
                    IsHidden = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Identity.BuyerWebhooks", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Identity.BuyerWebhookDeliveries",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BuyerWebhookId = table.Column<int>(type: "integer", nullable: false),
                    EventType = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    PayloadJson = table.Column<string>(type: "text", nullable: false),
                    State = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    AttemptCount = table.Column<int>(type: "integer", nullable: false),
                    NextAttemptAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DeliveredAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastStatusCode = table.Column<int>(type: "integer", nullable: true),
                    LastError = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModified = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsRemoved = table.Column<bool>(type: "boolean", nullable: false),
                    IsHidden = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Identity.BuyerWebhookDeliveries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Identity.BuyerWebhookDeliveries_Identity.BuyerWebhooks_Buye~",
                        column: x => x.BuyerWebhookId,
                        principalTable: "Identity.BuyerWebhooks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Identity.BuyerWebhookDeliveries_BuyerWebhookId",
                table: "Identity.BuyerWebhookDeliveries",
                column: "BuyerWebhookId");

            migrationBuilder.CreateIndex(
                name: "IX_Identity.BuyerWebhookDeliveries_State_NextAttemptAt",
                table: "Identity.BuyerWebhookDeliveries",
                columns: new[] { "State", "NextAttemptAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Identity.BuyerWebhooks_OwnerIdentityId",
                table: "Identity.BuyerWebhooks",
                column: "OwnerIdentityId");

            migrationBuilder.CreateIndex(
                name: "IX_Identity.BuyerWebhooks_PublicId",
                table: "Identity.BuyerWebhooks",
                column: "PublicId",
                unique: true);

            // City, state, and postal copy from the creator profile when the job has no ship-to yet.
            // Country stays null here because the profile stores it as an enum integer; reads fall back to the profile country.
            migrationBuilder.Sql("""
                UPDATE "Job.Jobs" AS j
                SET "ShipToCity" = a."City",
                    "ShipToState" = a."State",
                    "ShipToPostalCode" = a."PostalCode"
                FROM "Creator.Creators" AS c
                INNER JOIN "Address.Addresses" AS a ON a."Id" = c."AddressId"
                WHERE j."CreatorId" = c."Id"
                  AND j."ShipToCity" IS NULL
                  AND j."ShipToState" IS NULL
                  AND j."ShipToPostalCode" IS NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Identity.BuyerWebhookDeliveries");

            migrationBuilder.DropTable(
                name: "Identity.BuyerWebhooks");

            migrationBuilder.DropColumn(
                name: "BidDeadlineUtc",
                table: "Quote.BidLots");

            migrationBuilder.DropColumn(
                name: "DeadlineNotifiedAt",
                table: "Quote.BidLots");

            migrationBuilder.DropColumn(
                name: "BidDeadlineUtc",
                table: "Quote.BidLotParts");

            migrationBuilder.DropColumn(
                name: "BidDeadlineUtc",
                table: "Job.Jobs");

            migrationBuilder.DropColumn(
                name: "ShipToCity",
                table: "Job.Jobs");

            migrationBuilder.DropColumn(
                name: "ShipToCountry",
                table: "Job.Jobs");

            migrationBuilder.DropColumn(
                name: "ShipToPostalCode",
                table: "Job.Jobs");

            migrationBuilder.DropColumn(
                name: "ShipToState",
                table: "Job.Jobs");
        }
    }
}
