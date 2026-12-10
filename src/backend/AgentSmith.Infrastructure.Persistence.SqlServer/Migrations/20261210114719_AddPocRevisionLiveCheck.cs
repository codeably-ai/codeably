using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AgentSmith.Infrastructure.Persistence.SqlServer.Migrations
{
    /// <inheritdoc />
    public partial class AddPocRevisionLiveCheck : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "LiveScannedAtTicks",
                table: "PocRevisions",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LiveVerdictJson",
                table: "PocRevisions",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LiveScannedAtTicks",
                table: "PocRevisions");

            migrationBuilder.DropColumn(
                name: "LiveVerdictJson",
                table: "PocRevisions");
        }
    }
}
