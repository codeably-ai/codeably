using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace AgentSmith.Infrastructure.Persistence.Postgresql.Migrations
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
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AtTicks = table.Column<long>(type: "bigint", nullable: false),
                    Connection = table.Column<string>(type: "character varying(191)", maxLength: 191, nullable: false),
                    Environment = table.Column<string>(type: "character varying(191)", maxLength: 191, nullable: true),
                    CallerKind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Principal = table.Column<string>(type: "character varying(191)", maxLength: 191, nullable: true),
                    PersonName = table.Column<string>(type: "character varying(191)", maxLength: 191, nullable: true),
                    RunId = table.Column<string>(type: "character varying(191)", maxLength: 191, nullable: true),
                    PocId = table.Column<long>(type: "bigint", nullable: true),
                    Project = table.Column<string>(type: "character varying(191)", maxLength: 191, nullable: true),
                    AgentId = table.Column<string>(type: "character varying(191)", maxLength: 191, nullable: true),
                    Action = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    QueryJson = table.Column<string>(type: "text", nullable: true),
                    RowCount = table.Column<int>(type: "integer", nullable: true),
                    Outcome = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Refusal = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    DurationMs = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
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
