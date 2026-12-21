using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AgentSmith.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Review fix 2026-12-21 (09b1b): the access log keeps a refusal's structured code, and a connection access request is
    /// open at most once per connection and requester. MySQL runs this set too and has no partial index; it keeps one open
    /// request by the repository's check alone.
    /// </summary>
    public partial class AddRefusalCodeAndOneOpenRequest : Migration
    {
        private const string MySqlProvider = "Pomelo.EntityFrameworkCore.MySql";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "RefusalCode",
                table: "DataAccessEntries",
                type: "TEXT",
                maxLength: 64,
                nullable: true);

            if (migrationBuilder.ActiveProvider != MySqlProvider)
                migrationBuilder.CreateIndex(
                    name: "IX_ConnectionAccessRequests_OneOpen",
                    table: "ConnectionAccessRequests",
                    columns: new[] { "Connection", "Principal" },
                    unique: true,
                    filter: "\"State\" = 'open'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            if (migrationBuilder.ActiveProvider != MySqlProvider)
                migrationBuilder.DropIndex(
                    name: "IX_ConnectionAccessRequests_OneOpen",
                    table: "ConnectionAccessRequests");

            migrationBuilder.DropColumn(
                name: "RefusalCode",
                table: "DataAccessEntries");
        }
    }
}
