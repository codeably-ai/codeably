using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AgentSmith.Infrastructure.Persistence.SqlServer.Migrations
{
    /// <inheritdoc />
    public partial class AddRefusalCodeAndOneOpenRequest : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "RefusalCode",
                table: "DataAccessEntries",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ConnectionAccessRequests_OneOpen",
                table: "ConnectionAccessRequests",
                columns: new[] { "Connection", "Principal" },
                unique: true,
                filter: "[State] = 'open'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ConnectionAccessRequests_OneOpen",
                table: "ConnectionAccessRequests");

            migrationBuilder.DropColumn(
                name: "RefusalCode",
                table: "DataAccessEntries");
        }
    }
}
