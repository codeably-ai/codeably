using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AgentSmith.Infrastructure.Persistence.Postgresql.Migrations
{
    /// <inheritdoc />
    public partial class AddDeployWatch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "WatchFindingJson",
                table: "DeployRecords",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "WatchProposedAtTicks",
                table: "DeployRecords",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WatchRunId",
                table: "DeployRecords",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            // 2026-12-20-7534i: a deploy that settled before the watch existed is not watched afterwards.
            migrationBuilder.Sql("UPDATE \"DeployRecords\" SET \"WatchRunId\" = '' WHERE \"SettledAtTicks\" IS NOT NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "WatchFindingJson",
                table: "DeployRecords");

            migrationBuilder.DropColumn(
                name: "WatchProposedAtTicks",
                table: "DeployRecords");

            migrationBuilder.DropColumn(
                name: "WatchRunId",
                table: "DeployRecords");
        }
    }
}
