using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AgentSmith.Infrastructure.Persistence.SqlServer.Migrations
{
    /// <inheritdoc />
    public partial class AddInvestigationReturn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "HumanReview",
                table: "TicketSeries",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "HumanReview",
                table: "SpecDialogSessions",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "InvestigationPosterJson",
                table: "SpecDialogSessions",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InvestigationRunId",
                table: "SpecDialogSessions",
                type: "nvarchar(191)",
                maxLength: 191,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "HumanReview",
                table: "TicketSeries");

            migrationBuilder.DropColumn(
                name: "HumanReview",
                table: "SpecDialogSessions");

            migrationBuilder.DropColumn(
                name: "InvestigationPosterJson",
                table: "SpecDialogSessions");

            migrationBuilder.DropColumn(
                name: "InvestigationRunId",
                table: "SpecDialogSessions");
        }
    }
}
