using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AgentSmith.Infrastructure.Persistence.Postgresql.Migrations
{
    /// <inheritdoc />
    public partial class AddPocChat : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "HeldAtTicks",
                table: "SpecDialogSessions",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "HolderId",
                table: "SpecDialogSessions",
                type: "character varying(191)",
                maxLength: 191,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "PocId",
                table: "SpecDialogSessions",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_SpecDialogSessions_PocId",
                table: "SpecDialogSessions",
                column: "PocId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SpecDialogSessions_PocId",
                table: "SpecDialogSessions");

            migrationBuilder.DropColumn(
                name: "HeldAtTicks",
                table: "SpecDialogSessions");

            migrationBuilder.DropColumn(
                name: "HolderId",
                table: "SpecDialogSessions");

            migrationBuilder.DropColumn(
                name: "PocId",
                table: "SpecDialogSessions");
        }
    }
}
