using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Vectarr.Palooza.Context.Migrations
{
    /// <inheritdoc />
    public partial class AddCustomerProjects : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Project.Projects",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    CustomerDisplayName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Notes = table.Column<string>(type: "text", nullable: true),
                    DefaultMarkupPercent = table.Column<decimal>(type: "numeric(9,4)", precision: 9, scale: 4, nullable: false, defaultValue: 30m),
                    UsdToInrRate = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
                    ExchangeRateSourceNote = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    TaxLabel = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    ShareTokenHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    ShareTokenCreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ShareTokenRevokedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModified = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsRemoved = table.Column<bool>(type: "boolean", nullable: false),
                    IsHidden = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Project.Projects", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Project.Lines",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ProjectId = table.Column<int>(type: "integer", nullable: false),
                    PartNumber = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    Description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    PilotQuantity = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    CustomerNeed = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    LeadTime = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Shipping = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModified = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsRemoved = table.Column<bool>(type: "boolean", nullable: false),
                    IsHidden = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Project.Lines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Project.Lines_Project.Projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "Project.Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Project.LineFiles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ProjectLineId = table.Column<int>(type: "integer", nullable: false),
                    Url = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    Label = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModified = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsRemoved = table.Column<bool>(type: "boolean", nullable: false),
                    IsHidden = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Project.LineFiles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Project.LineFiles_Project.Lines_ProjectLineId",
                        column: x => x.ProjectLineId,
                        principalTable: "Project.Lines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Project.LineOptions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ProjectLineId = table.Column<int>(type: "integer", nullable: false),
                    Label = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    SupplierName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    UnitCost = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    CostCurrency = table.Column<int>(type: "integer", nullable: false),
                    MarkupPercentOverride = table.Column<decimal>(type: "numeric(9,4)", precision: 9, scale: 4, nullable: true),
                    CustomerNote = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModified = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsRemoved = table.Column<bool>(type: "boolean", nullable: false),
                    IsHidden = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Project.LineOptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Project.LineOptions_Project.Lines_ProjectLineId",
                        column: x => x.ProjectLineId,
                        principalTable: "Project.Lines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Project.Changes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ProjectId = table.Column<int>(type: "integer", nullable: false),
                    ProjectLineId = table.Column<int>(type: "integer", nullable: true),
                    ProjectLineOptionId = table.Column<int>(type: "integer", nullable: true),
                    PartNumber = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    OptionLabel = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Field = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    OldValue = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    NewValue = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    ChangedBy = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    CustomerVisible = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModified = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsRemoved = table.Column<bool>(type: "boolean", nullable: false),
                    IsHidden = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Project.Changes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Project.Changes_Project.LineOptions_ProjectLineOptionId",
                        column: x => x.ProjectLineOptionId,
                        principalTable: "Project.LineOptions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Project.Changes_Project.Lines_ProjectLineId",
                        column: x => x.ProjectLineId,
                        principalTable: "Project.Lines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Project.Changes_Project.Projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "Project.Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Project.Changes_ProjectId_CreatedDate",
                table: "Project.Changes",
                columns: new[] { "ProjectId", "CreatedDate" });

            migrationBuilder.CreateIndex(
                name: "IX_Project.Changes_ProjectLineId",
                table: "Project.Changes",
                column: "ProjectLineId");

            migrationBuilder.CreateIndex(
                name: "IX_Project.Changes_ProjectLineOptionId",
                table: "Project.Changes",
                column: "ProjectLineOptionId");

            migrationBuilder.CreateIndex(
                name: "IX_Project.LineFiles_ProjectLineId_SortOrder",
                table: "Project.LineFiles",
                columns: new[] { "ProjectLineId", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_Project.LineOptions_ProjectLineId_SortOrder",
                table: "Project.LineOptions",
                columns: new[] { "ProjectLineId", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_Project.Lines_ProjectId_SortOrder",
                table: "Project.Lines",
                columns: new[] { "ProjectId", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_Project.Projects_ShareTokenHash",
                table: "Project.Projects",
                column: "ShareTokenHash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Project.Changes");

            migrationBuilder.DropTable(
                name: "Project.LineFiles");

            migrationBuilder.DropTable(
                name: "Project.LineOptions");

            migrationBuilder.DropTable(
                name: "Project.Lines");

            migrationBuilder.DropTable(
                name: "Project.Projects");
        }
    }
}
