using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace AgentSmith.Infrastructure.Persistence.Postgresql.Migrations
{
    /// <inheritdoc />
    public partial class AddChatThreadLinks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ChatThreadLinks",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Platform = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ChannelId = table.Column<string>(type: "character varying(191)", maxLength: 191, nullable: false),
                    ThreadId = table.Column<string>(type: "character varying(191)", maxLength: 191, nullable: false),
                    ReplyEndpoint = table.Column<string>(type: "text", nullable: true),
                    DialogId = table.Column<string>(type: "character varying(191)", maxLength: 191, nullable: false),
                    SessionId = table.Column<string>(type: "character varying(191)", maxLength: 191, nullable: true),
                    Project = table.Column<string>(type: "character varying(191)", maxLength: 191, nullable: false),
                    TicketId = table.Column<string>(type: "character varying(191)", maxLength: 191, nullable: true),
                    LinkedBy = table.Column<string>(type: "character varying(191)", maxLength: 191, nullable: false),
                    LinkedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CardMessageId = table.Column<string>(type: "character varying(191)", maxLength: 191, nullable: true),
                    CardProposalId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChatThreadLinks", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ChatThreadLinks_DialogId",
                table: "ChatThreadLinks",
                column: "DialogId");

            migrationBuilder.CreateIndex(
                name: "IX_ChatThreadLinks_Platform_ThreadId",
                table: "ChatThreadLinks",
                columns: new[] { "Platform", "ThreadId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ChatThreadLinks_SessionId",
                table: "ChatThreadLinks",
                column: "SessionId");

            // 2026-12-06-d153b: a chat thread is a window onto a dashboard conversation now, so the spec-dialog sessions
            // Slack and Teams kept of their own are closed; their thread offers a new conversation through /spec.
            migrationBuilder.Sql("UPDATE \"SpecDialogSessions\" SET \"IsOpen\" = FALSE WHERE \"IsOpen\" AND LOWER(\"Platform\") IN ('slack', 'teams');");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The closed chat-platform sessions stay closed: nothing records which ones this migration closed.
            migrationBuilder.DropTable(
                name: "ChatThreadLinks");
        }
    }
}
