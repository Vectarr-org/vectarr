using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Vectarr.Palooza.Context.Migrations
{
    /// <inheritdoc />
    public partial class AddBuyerProjects : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Quote.BuyerProjects",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PublicId = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerIdentityId = table.Column<int>(type: "integer", nullable: false),
                    ReferenceNumber = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ClientReference = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Notes = table.Column<string>(type: "text", nullable: true),
                    Currency = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    AllowSplitBidding = table.Column<bool>(type: "boolean", nullable: false),
                    OfferWholePackage = table.Column<bool>(type: "boolean", nullable: false),
                    PublishedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModified = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsRemoved = table.Column<bool>(type: "boolean", nullable: false),
                    IsHidden = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Quote.BuyerProjects", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Quote.BuyerProjects_Identity.Identities_OwnerIdentityId",
                        column: x => x.OwnerIdentityId,
                        principalTable: "Identity.Identities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Quote.BuyerProjectLots",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BuyerProjectId = table.Column<int>(type: "integer", nullable: false),
                    BidLotId = table.Column<int>(type: "integer", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    SplitBidding = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModified = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsRemoved = table.Column<bool>(type: "boolean", nullable: false),
                    IsHidden = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Quote.BuyerProjectLots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Quote.BuyerProjectLots_Quote.BidLots_BidLotId",
                        column: x => x.BidLotId,
                        principalTable: "Quote.BidLots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Quote.BuyerProjectLots_Quote.BuyerProjects_BuyerProjectId",
                        column: x => x.BuyerProjectId,
                        principalTable: "Quote.BuyerProjects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Quote.BuyerProjectOrders",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PublicId = table.Column<Guid>(type: "uuid", nullable: false),
                    BuyerProjectId = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ChargeStatus = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ChargeMessage = table.Column<string>(type: "text", nullable: false),
                    Currency = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    Total = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModified = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsRemoved = table.Column<bool>(type: "boolean", nullable: false),
                    IsHidden = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Quote.BuyerProjectOrders", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Quote.BuyerProjectOrders_Quote.BuyerProjects_BuyerProjectId",
                        column: x => x.BuyerProjectId,
                        principalTable: "Quote.BuyerProjects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Quote.BuyerProjectPackages",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PublicId = table.Column<Guid>(type: "uuid", nullable: false),
                    BuyerProjectId = table.Column<int>(type: "integer", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModified = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsRemoved = table.Column<bool>(type: "boolean", nullable: false),
                    IsHidden = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Quote.BuyerProjectPackages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Quote.BuyerProjectPackages_Quote.BuyerProjects_BuyerProject~",
                        column: x => x.BuyerProjectId,
                        principalTable: "Quote.BuyerProjects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Quote.BuyerProjectPartEvents",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BuyerProjectId = table.Column<int>(type: "integer", nullable: false),
                    BidLotPartId = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    At = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModified = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsRemoved = table.Column<bool>(type: "boolean", nullable: false),
                    IsHidden = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Quote.BuyerProjectPartEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Quote.BuyerProjectPartEvents_Quote.BidLotParts_BidLotPartId",
                        column: x => x.BidLotPartId,
                        principalTable: "Quote.BidLotParts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Quote.BuyerProjectPartEvents_Quote.BuyerProjects_BuyerProje~",
                        column: x => x.BuyerProjectId,
                        principalTable: "Quote.BuyerProjects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Quote.BuyerProjectPartStates",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BuyerProjectId = table.Column<int>(type: "integer", nullable: false),
                    BidLotPartId = table.Column<int>(type: "integer", nullable: false),
                    QuestionsOpen = table.Column<bool>(type: "boolean", nullable: false),
                    ProgressStatus = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    CustomerStatus = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModified = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsRemoved = table.Column<bool>(type: "boolean", nullable: false),
                    IsHidden = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Quote.BuyerProjectPartStates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Quote.BuyerProjectPartStates_Quote.BidLotParts_BidLotPartId",
                        column: x => x.BidLotPartId,
                        principalTable: "Quote.BidLotParts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Quote.BuyerProjectPartStates_Quote.BuyerProjects_BuyerProje~",
                        column: x => x.BuyerProjectId,
                        principalTable: "Quote.BuyerProjects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Quote.BuyerProjectOrderLines",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BuyerProjectOrderId = table.Column<int>(type: "integer", nullable: false),
                    BuyerProjectBidId = table.Column<int>(type: "integer", nullable: false),
                    BidPublicId = table.Column<Guid>(type: "uuid", nullable: false),
                    Scope = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    SupplierLabel = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    SupplierName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    SupplierCity = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    SupplierState = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    Amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    EstimatedShipping = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    LeadDays = table.Column<int>(type: "integer", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModified = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsRemoved = table.Column<bool>(type: "boolean", nullable: false),
                    IsHidden = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Quote.BuyerProjectOrderLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Quote.BuyerProjectOrderLines_Quote.BuyerProjectOrders_Buyer~",
                        column: x => x.BuyerProjectOrderId,
                        principalTable: "Quote.BuyerProjectOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Quote.BuyerProjectBids",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PublicId = table.Column<Guid>(type: "uuid", nullable: false),
                    BuyerProjectId = table.Column<int>(type: "integer", nullable: false),
                    WorkshopId = table.Column<int>(type: "integer", nullable: false),
                    Scope = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    BidLotId = table.Column<int>(type: "integer", nullable: true),
                    BuyerProjectPackageId = table.Column<int>(type: "integer", nullable: true),
                    Amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    EstimatedShipping = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    Currency = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    LeadDays = table.Column<int>(type: "integer", nullable: false),
                    Notes = table.Column<string>(type: "text", nullable: true),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    SubmittedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModified = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsRemoved = table.Column<bool>(type: "boolean", nullable: false),
                    IsHidden = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Quote.BuyerProjectBids", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Quote.BuyerProjectBids_Quote.BidLots_BidLotId",
                        column: x => x.BidLotId,
                        principalTable: "Quote.BidLots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Quote.BuyerProjectBids_Quote.BuyerProjectPackages_BuyerProj~",
                        column: x => x.BuyerProjectPackageId,
                        principalTable: "Quote.BuyerProjectPackages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Quote.BuyerProjectBids_Quote.BuyerProjects_BuyerProjectId",
                        column: x => x.BuyerProjectId,
                        principalTable: "Quote.BuyerProjects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Quote.BuyerProjectBids_Workshop.Workshops_WorkshopId",
                        column: x => x.WorkshopId,
                        principalTable: "Workshop.Workshops",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Quote.BuyerProjectPackageLots",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BuyerProjectPackageId = table.Column<int>(type: "integer", nullable: false),
                    BidLotId = table.Column<int>(type: "integer", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModified = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsRemoved = table.Column<bool>(type: "boolean", nullable: false),
                    IsHidden = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Quote.BuyerProjectPackageLots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Quote.BuyerProjectPackageLots_Quote.BidLots_BidLotId",
                        column: x => x.BidLotId,
                        principalTable: "Quote.BidLots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Quote.BuyerProjectPackageLots_Quote.BuyerProjectPackages_Bu~",
                        column: x => x.BuyerProjectPackageId,
                        principalTable: "Quote.BuyerProjectPackages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Quote.BuyerProjectOrderLineParts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BuyerProjectOrderLineId = table.Column<int>(type: "integer", nullable: false),
                    PartPublicId = table.Column<Guid>(type: "uuid", nullable: false),
                    PartNumber = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Quantity = table.Column<int>(type: "integer", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModified = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsRemoved = table.Column<bool>(type: "boolean", nullable: false),
                    IsHidden = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Quote.BuyerProjectOrderLineParts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Quote.BuyerProjectOrderLineParts_Quote.BuyerProjectOrderLin~",
                        column: x => x.BuyerProjectOrderLineId,
                        principalTable: "Quote.BuyerProjectOrderLines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Quote.BuyerProjectAwards",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PublicId = table.Column<Guid>(type: "uuid", nullable: false),
                    BuyerProjectId = table.Column<int>(type: "integer", nullable: false),
                    BuyerProjectBidId = table.Column<int>(type: "integer", nullable: false),
                    AwardedByIdentityId = table.Column<int>(type: "integer", nullable: false),
                    OnBehalfOfBuyer = table.Column<bool>(type: "boolean", nullable: false),
                    AwardedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModified = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsRemoved = table.Column<bool>(type: "boolean", nullable: false),
                    IsHidden = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Quote.BuyerProjectAwards", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Quote.BuyerProjectAwards_Quote.BuyerProjectBids_BuyerProjec~",
                        column: x => x.BuyerProjectBidId,
                        principalTable: "Quote.BuyerProjectBids",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Quote.BuyerProjectAwards_Quote.BuyerProjects_BuyerProjectId",
                        column: x => x.BuyerProjectId,
                        principalTable: "Quote.BuyerProjects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Quote.BuyerProjectBidLotAmounts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BuyerProjectBidId = table.Column<int>(type: "integer", nullable: false),
                    BidLotId = table.Column<int>(type: "integer", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModified = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsRemoved = table.Column<bool>(type: "boolean", nullable: false),
                    IsHidden = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Quote.BuyerProjectBidLotAmounts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Quote.BuyerProjectBidLotAmounts_Quote.BidLots_BidLotId",
                        column: x => x.BidLotId,
                        principalTable: "Quote.BidLots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Quote.BuyerProjectBidLotAmounts_Quote.BuyerProjectBids_Buye~",
                        column: x => x.BuyerProjectBidId,
                        principalTable: "Quote.BuyerProjectBids",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Quote.BuyerProjectBidParts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BuyerProjectBidId = table.Column<int>(type: "integer", nullable: false),
                    BidLotPartId = table.Column<int>(type: "integer", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModified = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsRemoved = table.Column<bool>(type: "boolean", nullable: false),
                    IsHidden = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Quote.BuyerProjectBidParts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Quote.BuyerProjectBidParts_Quote.BidLotParts_BidLotPartId",
                        column: x => x.BidLotPartId,
                        principalTable: "Quote.BidLotParts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Quote.BuyerProjectBidParts_Quote.BuyerProjectBids_BuyerProj~",
                        column: x => x.BuyerProjectBidId,
                        principalTable: "Quote.BuyerProjectBids",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BuyerProjectAwards_BuyerProjectBidId",
                table: "Quote.BuyerProjectAwards",
                column: "BuyerProjectBidId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BuyerProjectAwards_BuyerProjectId",
                table: "Quote.BuyerProjectAwards",
                column: "BuyerProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BuyerProjectAwards_PublicId",
                table: "Quote.BuyerProjectAwards",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BuyerProjectBidLotAmounts_BidLotId",
                table: "Quote.BuyerProjectBidLotAmounts",
                column: "BidLotId");

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BuyerProjectBidLotAmounts_BuyerProjectBidId_BidLotId",
                table: "Quote.BuyerProjectBidLotAmounts",
                columns: new[] { "BuyerProjectBidId", "BidLotId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BuyerProjectBidParts_BidLotPartId",
                table: "Quote.BuyerProjectBidParts",
                column: "BidLotPartId");

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BuyerProjectBidParts_BuyerProjectBidId_BidLotPartId",
                table: "Quote.BuyerProjectBidParts",
                columns: new[] { "BuyerProjectBidId", "BidLotPartId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BuyerProjectBids_BidLotId",
                table: "Quote.BuyerProjectBids",
                column: "BidLotId");

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BuyerProjectBids_BuyerProjectId_Status",
                table: "Quote.BuyerProjectBids",
                columns: new[] { "BuyerProjectId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BuyerProjectBids_BuyerProjectPackageId",
                table: "Quote.BuyerProjectBids",
                column: "BuyerProjectPackageId");

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BuyerProjectBids_PublicId",
                table: "Quote.BuyerProjectBids",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BuyerProjectBids_WorkshopId",
                table: "Quote.BuyerProjectBids",
                column: "WorkshopId");

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BuyerProjectLots_BidLotId",
                table: "Quote.BuyerProjectLots",
                column: "BidLotId",
                unique: true,
                filter: "\"IsRemoved\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BuyerProjectLots_BuyerProjectId",
                table: "Quote.BuyerProjectLots",
                column: "BuyerProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BuyerProjectOrderLineParts_BuyerProjectOrderLineId",
                table: "Quote.BuyerProjectOrderLineParts",
                column: "BuyerProjectOrderLineId");

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BuyerProjectOrderLines_BuyerProjectOrderId",
                table: "Quote.BuyerProjectOrderLines",
                column: "BuyerProjectOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BuyerProjectOrders_BuyerProjectId",
                table: "Quote.BuyerProjectOrders",
                column: "BuyerProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BuyerProjectOrders_PublicId",
                table: "Quote.BuyerProjectOrders",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BuyerProjectPackageLots_BidLotId",
                table: "Quote.BuyerProjectPackageLots",
                column: "BidLotId");

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BuyerProjectPackageLots_BuyerProjectPackageId_BidLotId",
                table: "Quote.BuyerProjectPackageLots",
                columns: new[] { "BuyerProjectPackageId", "BidLotId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BuyerProjectPackages_BuyerProjectId",
                table: "Quote.BuyerProjectPackages",
                column: "BuyerProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BuyerProjectPackages_PublicId",
                table: "Quote.BuyerProjectPackages",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BuyerProjectPartEvents_BidLotPartId",
                table: "Quote.BuyerProjectPartEvents",
                column: "BidLotPartId");

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BuyerProjectPartEvents_BuyerProjectId_BidLotPartId_At",
                table: "Quote.BuyerProjectPartEvents",
                columns: new[] { "BuyerProjectId", "BidLotPartId", "At" });

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BuyerProjectPartStates_BidLotPartId",
                table: "Quote.BuyerProjectPartStates",
                column: "BidLotPartId",
                unique: true,
                filter: "\"IsRemoved\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BuyerProjectPartStates_BuyerProjectId",
                table: "Quote.BuyerProjectPartStates",
                column: "BuyerProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BuyerProjects_OwnerIdentityId_ClientReference",
                table: "Quote.BuyerProjects",
                columns: new[] { "OwnerIdentityId", "ClientReference" },
                unique: true,
                filter: "\"ClientReference\" IS NOT NULL AND \"IsRemoved\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BuyerProjects_PublicId",
                table: "Quote.BuyerProjects",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BuyerProjects_ReferenceNumber",
                table: "Quote.BuyerProjects",
                column: "ReferenceNumber",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Quote.BuyerProjectAwards");

            migrationBuilder.DropTable(
                name: "Quote.BuyerProjectBidLotAmounts");

            migrationBuilder.DropTable(
                name: "Quote.BuyerProjectBidParts");

            migrationBuilder.DropTable(
                name: "Quote.BuyerProjectLots");

            migrationBuilder.DropTable(
                name: "Quote.BuyerProjectOrderLineParts");

            migrationBuilder.DropTable(
                name: "Quote.BuyerProjectPackageLots");

            migrationBuilder.DropTable(
                name: "Quote.BuyerProjectPartEvents");

            migrationBuilder.DropTable(
                name: "Quote.BuyerProjectPartStates");

            migrationBuilder.DropTable(
                name: "Quote.BuyerProjectBids");

            migrationBuilder.DropTable(
                name: "Quote.BuyerProjectOrderLines");

            migrationBuilder.DropTable(
                name: "Quote.BuyerProjectPackages");

            migrationBuilder.DropTable(
                name: "Quote.BuyerProjectOrders");

            migrationBuilder.DropTable(
                name: "Quote.BuyerProjects");
        }
    }
}
