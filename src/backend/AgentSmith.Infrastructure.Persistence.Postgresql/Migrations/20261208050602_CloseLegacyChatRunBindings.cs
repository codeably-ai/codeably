using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AgentSmith.Infrastructure.Persistence.Postgresql.Migrations
{
    /// <inheritdoc />
    public partial class CloseLegacyChatRunBindings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 2026-12-06-d153e: a binding written before the upgrade belongs to a run a chat command started; its question
            // was answered by free text or by a button bound to the thread's newest run, which are both gone. Closing it
            // leaves that run's questions and end to the dashboard. The close time is the row's own last write.
            migrationBuilder.Sql("UPDATE \"ChatRunBindings\" SET \"ClosedAt\" = \"UpdatedAt\" WHERE \"ClosedAt\" IS NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Which bindings were open before the upgrade is not kept, so nothing is reopened.
        }
    }
}
