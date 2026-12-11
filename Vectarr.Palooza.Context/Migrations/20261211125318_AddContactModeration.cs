using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Vectarr.Palooza.Context.Migrations
{
    /// <inheritdoc />
    public partial class AddContactModeration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ReviewStatus",
                table: "Quote.BidLots",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ReviewStatus",
                table: "Quote.BidLotParts",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ReviewStatus",
                table: "Quote.BidLotPartQuestions",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ReviewStatus",
                table: "Quote.BidLotPartAnswers",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "HeldForReview",
                table: "Job.ChatMessages",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "BanReason",
                table: "Identity.BuyerApiKeys",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "BannedAt",
                table: "Identity.BuyerApiKeys",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Identity.AccountBans",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    IdentityId = table.Column<int>(type: "integer", nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    BannedByIdentityId = table.Column<int>(type: "integer", nullable: false),
                    BannedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LiftedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LiftedByIdentityId = table.Column<int>(type: "integer", nullable: true),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModified = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsRemoved = table.Column<bool>(type: "boolean", nullable: false),
                    IsHidden = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Identity.AccountBans", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Quote.ContactFlags",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PublicId = table.Column<Guid>(type: "uuid", nullable: false),
                    ContentType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    ContentId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    AuthorIdentityId = table.Column<int>(type: "integer", nullable: false),
                    ApiKeyId = table.Column<Guid>(type: "uuid", nullable: true),
                    PatternsJson = table.Column<string>(type: "text", nullable: false),
                    Snippet = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    FullText = table.Column<string>(type: "text", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModified = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsRemoved = table.Column<bool>(type: "boolean", nullable: false),
                    IsHidden = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Quote.ContactFlags", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Quote.ModerationAudits",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AdminIdentityId = table.Column<int>(type: "integer", nullable: false),
                    Action = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    TargetType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    TargetId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModified = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsRemoved = table.Column<bool>(type: "boolean", nullable: false),
                    IsHidden = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Quote.ModerationAudits", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Identity.AccountBans_IdentityId",
                table: "Identity.AccountBans",
                column: "IdentityId");

            migrationBuilder.CreateIndex(
                name: "IX_Quote.ContactFlags_PublicId",
                table: "Quote.ContactFlags",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Quote.ContactFlags_Status_ContentType_AuthorIdentityId",
                table: "Quote.ContactFlags",
                columns: new[] { "Status", "ContentType", "AuthorIdentityId" });

            migrationBuilder.CreateIndex(
                name: "IX_Quote.ModerationAudits_CreatedDate",
                table: "Quote.ModerationAudits",
                column: "CreatedDate");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Identity.AccountBans");

            migrationBuilder.DropTable(
                name: "Quote.ContactFlags");

            migrationBuilder.DropTable(
                name: "Quote.ModerationAudits");

            migrationBuilder.DropColumn(
                name: "ReviewStatus",
                table: "Quote.BidLots");

            migrationBuilder.DropColumn(
                name: "ReviewStatus",
                table: "Quote.BidLotParts");

            migrationBuilder.DropColumn(
                name: "ReviewStatus",
                table: "Quote.BidLotPartQuestions");

            migrationBuilder.DropColumn(
                name: "ReviewStatus",
                table: "Quote.BidLotPartAnswers");

            migrationBuilder.DropColumn(
                name: "HeldForReview",
                table: "Job.ChatMessages");

            migrationBuilder.DropColumn(
                name: "BanReason",
                table: "Identity.BuyerApiKeys");

            migrationBuilder.DropColumn(
                name: "BannedAt",
                table: "Identity.BuyerApiKeys");
        }
    }
}
