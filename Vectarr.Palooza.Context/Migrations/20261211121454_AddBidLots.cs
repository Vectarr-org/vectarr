using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Vectarr.Palooza.Context.Migrations
{
    /// <inheritdoc />
    public partial class AddBidLots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Identity.BuyerApiKeys",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PublicId = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerIdentityId = table.Column<int>(type: "integer", nullable: false),
                    OwnerUserId = table.Column<int>(type: "integer", nullable: false),
                    Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    KeyPrefix = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    KeyHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    LastUsedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RevokedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModified = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsRemoved = table.Column<bool>(type: "boolean", nullable: false),
                    IsHidden = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Identity.BuyerApiKeys", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Identity.BuyerApiKeys_Identity.Identities_OwnerIdentityId",
                        column: x => x.OwnerIdentityId,
                        principalTable: "Identity.Identities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Quote.ApiIdempotencyRecords",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    OwnerIdentityId = table.Column<int>(type: "integer", nullable: false),
                    Key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Route = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    RequestHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    LotPublicIds = table.Column<string>(type: "text", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModified = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsRemoved = table.Column<bool>(type: "boolean", nullable: false),
                    IsHidden = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Quote.ApiIdempotencyRecords", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Quote.BidLots",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PublicId = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerIdentityId = table.Column<int>(type: "integer", nullable: false),
                    ReferenceNumber = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ClientReference = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Notes = table.Column<string>(type: "text", nullable: true),
                    Kind = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    Process = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    Folder = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    City = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    State = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    PostalCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    Country = table.Column<string>(type: "character varying(56)", maxLength: 56, nullable: true),
                    ManifestHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    PublishedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModified = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsRemoved = table.Column<bool>(type: "boolean", nullable: false),
                    IsHidden = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Quote.BidLots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Quote.BidLots_Identity.Identities_OwnerIdentityId",
                        column: x => x.OwnerIdentityId,
                        principalTable: "Identity.Identities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Quote.BidLotParts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PublicId = table.Column<Guid>(type: "uuid", nullable: false),
                    BidLotId = table.Column<int>(type: "integer", nullable: false),
                    ClientReference = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    PartNumber = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    PartName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    Quantity = table.Column<int>(type: "integer", nullable: false),
                    Material = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    Process = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    ProcessDetail = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ThicknessMm = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    SizeMm = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    Hands = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    FinishCode = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    FinishText = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    FinishLotId = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    QtyPerCart = table.Column<int>(type: "integer", nullable: true),
                    Requirements = table.Column<string>(type: "text", nullable: true),
                    Notes = table.Column<string>(type: "text", nullable: true),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    City = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    State = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    PostalCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    Country = table.Column<string>(type: "character varying(56)", maxLength: 56, nullable: true),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModified = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsRemoved = table.Column<bool>(type: "boolean", nullable: false),
                    IsHidden = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Quote.BidLotParts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Quote.BidLotParts_Quote.BidLots_BidLotId",
                        column: x => x.BidLotId,
                        principalTable: "Quote.BidLots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Quote.BidLotFiles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PublicId = table.Column<Guid>(type: "uuid", nullable: false),
                    BidLotId = table.Column<int>(type: "integer", nullable: true),
                    BidLotPartId = table.Column<int>(type: "integer", nullable: true),
                    FileName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    StoredFileName = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    ContentType = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    ByteSize = table.Column<long>(type: "bigint", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModified = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsRemoved = table.Column<bool>(type: "boolean", nullable: false),
                    IsHidden = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Quote.BidLotFiles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Quote.BidLotFiles_Quote.BidLotParts_BidLotPartId",
                        column: x => x.BidLotPartId,
                        principalTable: "Quote.BidLotParts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Quote.BidLotFiles_Quote.BidLots_BidLotId",
                        column: x => x.BidLotId,
                        principalTable: "Quote.BidLots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Quote.BidLotReceivedBids",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PublicId = table.Column<Guid>(type: "uuid", nullable: false),
                    BidLotPartId = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    Currency = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true),
                    LeadDays = table.Column<int>(type: "integer", nullable: true),
                    Notes = table.Column<string>(type: "text", nullable: true),
                    ReceivedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    WorkshopId = table.Column<int>(type: "integer", nullable: true),
                    SupplierName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    UnitCost = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    MarkupPercent = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                    InternalNotes = table.Column<string>(type: "text", nullable: true),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModified = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsRemoved = table.Column<bool>(type: "boolean", nullable: false),
                    IsHidden = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Quote.BidLotReceivedBids", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Quote.BidLotReceivedBids_Quote.BidLotParts_BidLotPartId",
                        column: x => x.BidLotPartId,
                        principalTable: "Quote.BidLotParts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Identity.BuyerApiKeys_KeyHash",
                table: "Identity.BuyerApiKeys",
                column: "KeyHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Identity.BuyerApiKeys_OwnerIdentityId",
                table: "Identity.BuyerApiKeys",
                column: "OwnerIdentityId");

            migrationBuilder.CreateIndex(
                name: "IX_Identity.BuyerApiKeys_PublicId",
                table: "Identity.BuyerApiKeys",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Quote.ApiIdempotencyRecords_OwnerIdentityId_Route_Key",
                table: "Quote.ApiIdempotencyRecords",
                columns: new[] { "OwnerIdentityId", "Route", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BidLotFiles_BidLotId",
                table: "Quote.BidLotFiles",
                column: "BidLotId");

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BidLotFiles_BidLotPartId",
                table: "Quote.BidLotFiles",
                column: "BidLotPartId");

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BidLotFiles_PublicId",
                table: "Quote.BidLotFiles",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BidLotParts_BidLotId_ClientReference",
                table: "Quote.BidLotParts",
                columns: new[] { "BidLotId", "ClientReference" },
                unique: true,
                filter: "\"ClientReference\" IS NOT NULL AND \"IsRemoved\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BidLotParts_PublicId",
                table: "Quote.BidLotParts",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BidLotReceivedBids_BidLotPartId",
                table: "Quote.BidLotReceivedBids",
                column: "BidLotPartId");

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BidLotReceivedBids_PublicId",
                table: "Quote.BidLotReceivedBids",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BidLots_OwnerIdentityId_ClientReference",
                table: "Quote.BidLots",
                columns: new[] { "OwnerIdentityId", "ClientReference" },
                unique: true,
                filter: "\"ClientReference\" IS NOT NULL AND \"IsRemoved\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BidLots_PublicId",
                table: "Quote.BidLots",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BidLots_ReferenceNumber",
                table: "Quote.BidLots",
                column: "ReferenceNumber",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Identity.BuyerApiKeys");

            migrationBuilder.DropTable(
                name: "Quote.ApiIdempotencyRecords");

            migrationBuilder.DropTable(
                name: "Quote.BidLotFiles");

            migrationBuilder.DropTable(
                name: "Quote.BidLotReceivedBids");

            migrationBuilder.DropTable(
                name: "Quote.BidLotParts");

            migrationBuilder.DropTable(
                name: "Quote.BidLots");
        }
    }
}
