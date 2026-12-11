using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Vectarr.Palooza.Context.Migrations
{
    /// <inheritdoc />
    public partial class AddPartQuestions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Quote.BidLotPartEvents",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PublicId = table.Column<Guid>(type: "uuid", nullable: false),
                    BidLotPartId = table.Column<int>(type: "integer", nullable: false),
                    EventType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    ActorLabel = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    QuestionId = table.Column<Guid>(type: "uuid", nullable: true),
                    Body = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    PriorBody = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    BidCount = table.Column<int>(type: "integer", nullable: true),
                    BidDeadlineUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    OccurredAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModified = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsRemoved = table.Column<bool>(type: "boolean", nullable: false),
                    IsHidden = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Quote.BidLotPartEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Quote.BidLotPartEvents_Quote.BidLotParts_BidLotPartId",
                        column: x => x.BidLotPartId,
                        principalTable: "Quote.BidLotParts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Quote.BidLotPartQuestions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PublicId = table.Column<Guid>(type: "uuid", nullable: false),
                    BidLotPartId = table.Column<int>(type: "integer", nullable: false),
                    AskerIdentityId = table.Column<int>(type: "integer", nullable: false),
                    WorkshopId = table.Column<int>(type: "integer", nullable: true),
                    AuthorLabel = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Body = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    HiddenByModerator = table.Column<bool>(type: "boolean", nullable: false),
                    Reported = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModified = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsRemoved = table.Column<bool>(type: "boolean", nullable: false),
                    IsHidden = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Quote.BidLotPartQuestions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Quote.BidLotPartQuestions_Quote.BidLotParts_BidLotPartId",
                        column: x => x.BidLotPartId,
                        principalTable: "Quote.BidLotParts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Quote.BidLotPartAnswers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PublicId = table.Column<Guid>(type: "uuid", nullable: false),
                    QuestionId = table.Column<int>(type: "integer", nullable: false),
                    Body = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    HiddenByModerator = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModified = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsRemoved = table.Column<bool>(type: "boolean", nullable: false),
                    IsHidden = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Quote.BidLotPartAnswers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Quote.BidLotPartAnswers_Quote.BidLotPartQuestions_QuestionId",
                        column: x => x.QuestionId,
                        principalTable: "Quote.BidLotPartQuestions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BidLotPartAnswers_PublicId",
                table: "Quote.BidLotPartAnswers",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BidLotPartAnswers_QuestionId",
                table: "Quote.BidLotPartAnswers",
                column: "QuestionId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BidLotPartEvents_BidLotPartId_OccurredAt",
                table: "Quote.BidLotPartEvents",
                columns: new[] { "BidLotPartId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BidLotPartEvents_PublicId",
                table: "Quote.BidLotPartEvents",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BidLotPartQuestions_BidLotPartId_AskerIdentityId",
                table: "Quote.BidLotPartQuestions",
                columns: new[] { "BidLotPartId", "AskerIdentityId" });

            migrationBuilder.CreateIndex(
                name: "IX_Quote.BidLotPartQuestions_PublicId",
                table: "Quote.BidLotPartQuestions",
                column: "PublicId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Quote.BidLotPartAnswers");

            migrationBuilder.DropTable(
                name: "Quote.BidLotPartEvents");

            migrationBuilder.DropTable(
                name: "Quote.BidLotPartQuestions");
        }
    }
}
