using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AgentSmith.Infrastructure.Persistence.SqlServer.Migrations
{
    /// <inheritdoc />
    public partial class AddPocPreview : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "PreviewActiveAtTicks",
                table: "Pocs",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PreviewRunId",
                table: "Pocs",
                type: "nvarchar(191)",
                maxLength: 191,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PreviewState",
                table: "Pocs",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PreviewTemplateVersion",
                table: "Pocs",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PocPreviewSlots",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    Awake = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PocPreviewSlots", x => x.Id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PocPreviewSlots");

            migrationBuilder.DropColumn(
                name: "PreviewActiveAtTicks",
                table: "Pocs");

            migrationBuilder.DropColumn(
                name: "PreviewRunId",
                table: "Pocs");

            migrationBuilder.DropColumn(
                name: "PreviewState",
                table: "Pocs");

            migrationBuilder.DropColumn(
                name: "PreviewTemplateVersion",
                table: "Pocs");
        }
    }
}
