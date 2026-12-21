using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AgentSmith.Infrastructure.Persistence.SqlServer.Migrations
{
    /// <inheritdoc />
    public partial class AddBranchPreviews : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Branch",
                table: "Previews",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Folder",
                table: "Previews",
                type: "nvarchar(512)",
                maxLength: 512,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Key",
                table: "Previews",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Project",
                table: "Previews",
                type: "nvarchar(191)",
                maxLength: 191,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Repo",
                table: "Previews",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Target",
                table: "Previews",
                type: "nvarchar(63)",
                maxLength: 63,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Ticket",
                table: "Previews",
                type: "nvarchar(191)",
                maxLength: 191,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Project",
                table: "PocPreviewSlots",
                type: "nvarchar(191)",
                maxLength: 191,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Previews_Project_Ticket",
                table: "Previews",
                columns: new[] { "Project", "Ticket" },
                unique: true,
                filter: "[Project] IS NOT NULL AND [Ticket] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PocPreviewSlots_Project",
                table: "PocPreviewSlots",
                column: "Project",
                unique: true,
                filter: "[Project] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Previews_Project_Ticket",
                table: "Previews");

            migrationBuilder.DropIndex(
                name: "IX_PocPreviewSlots_Project",
                table: "PocPreviewSlots");

            migrationBuilder.DropColumn(
                name: "Branch",
                table: "Previews");

            migrationBuilder.DropColumn(
                name: "Folder",
                table: "Previews");

            migrationBuilder.DropColumn(
                name: "Key",
                table: "Previews");

            migrationBuilder.DropColumn(
                name: "Project",
                table: "Previews");

            migrationBuilder.DropColumn(
                name: "Repo",
                table: "Previews");

            migrationBuilder.DropColumn(
                name: "Target",
                table: "Previews");

            migrationBuilder.DropColumn(
                name: "Ticket",
                table: "Previews");

            migrationBuilder.DropColumn(
                name: "Project",
                table: "PocPreviewSlots");
        }
    }
}
