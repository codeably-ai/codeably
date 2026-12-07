using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AgentSmith.Infrastructure.Persistence.Postgresql.Migrations
{
    /// <inheritdoc />
    public partial class AddChatIdentityLinks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ChatIdentityLinks",
                columns: table => new
                {
                    Platform = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ChatUserId = table.Column<string>(type: "character varying(191)", maxLength: 191, nullable: false),
                    Subject = table.Column<string>(type: "character varying(191)", maxLength: 191, nullable: false),
                    TokenId = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    LinkedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChatIdentityLinks", x => new { x.Platform, x.ChatUserId });
                });

            migrationBuilder.CreateTable(
                name: "ChatLinkCodes",
                columns: table => new
                {
                    CodeHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Platform = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ChatUserId = table.Column<string>(type: "character varying(191)", maxLength: 191, nullable: false),
                    ChatUserName = table.Column<string>(type: "character varying(191)", maxLength: 191, nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChatLinkCodes", x => x.CodeHash);
                });

            migrationBuilder.CreateTable(
                name: "ChatLinkNotices",
                columns: table => new
                {
                    Platform = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ChatUserId = table.Column<string>(type: "character varying(191)", maxLength: 191, nullable: false),
                    SentAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChatLinkNotices", x => new { x.Platform, x.ChatUserId });
                });

            migrationBuilder.CreateIndex(
                name: "IX_ChatIdentityLinks_TokenId",
                table: "ChatIdentityLinks",
                column: "TokenId");

            migrationBuilder.CreateIndex(
                name: "IX_ChatLinkCodes_Platform_ChatUserId",
                table: "ChatLinkCodes",
                columns: new[] { "Platform", "ChatUserId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ChatIdentityLinks");

            migrationBuilder.DropTable(
                name: "ChatLinkCodes");

            migrationBuilder.DropTable(
                name: "ChatLinkNotices");
        }
    }
}
