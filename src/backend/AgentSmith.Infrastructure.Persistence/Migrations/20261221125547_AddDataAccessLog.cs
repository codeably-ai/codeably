using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AgentSmith.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDataAccessLog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DataAccessEntries",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    AtTicks = table.Column<long>(type: "INTEGER", nullable: false),
                    Connection = table.Column<string>(type: "TEXT", maxLength: 191, nullable: false),
                    Environment = table.Column<string>(type: "TEXT", maxLength: 191, nullable: true),
                    CallerKind = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    Principal = table.Column<string>(type: "TEXT", maxLength: 191, nullable: true),
                    PersonName = table.Column<string>(type: "TEXT", maxLength: 191, nullable: true),
                    RunId = table.Column<string>(type: "TEXT", maxLength: 191, nullable: true),
                    PocId = table.Column<long>(type: "INTEGER", nullable: true),
                    Project = table.Column<string>(type: "TEXT", maxLength: 191, nullable: true),
                    AgentId = table.Column<string>(type: "TEXT", maxLength: 191, nullable: true),
                    Action = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    QueryJson = table.Column<string>(type: "TEXT", nullable: true),
                    RowCount = table.Column<int>(type: "INTEGER", nullable: true),
                    Outcome = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    Refusal = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    DurationMs = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DataAccessEntries", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DataAccessEntries_Connection_AtTicks",
                table: "DataAccessEntries",
                columns: new[] { "Connection", "AtTicks" });

            migrationBuilder.CreateIndex(
                name: "IX_DataAccessEntries_PocId_AtTicks",
                table: "DataAccessEntries",
                columns: new[] { "PocId", "AtTicks" });

            migrationBuilder.CreateIndex(
                name: "IX_DataAccessEntries_RunId",
                table: "DataAccessEntries",
                column: "RunId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DataAccessEntries");
        }
    }
}
