using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace AgentSmith.Infrastructure.Persistence.Postgresql.Migrations
{
    /// <inheritdoc />
    public partial class AddConnectionScopeTests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ConnectionScopeTests",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Connection = table.Column<string>(type: "character varying(191)", maxLength: 191, nullable: false),
                    Fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    State = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    MailboxStatus = table.Column<int>(type: "integer", nullable: true),
                    MailboxCode = table.Column<string>(type: "character varying(191)", maxLength: 191, nullable: true),
                    ProbeStatus = table.Column<int>(type: "integer", nullable: true),
                    ProbeCode = table.Column<string>(type: "character varying(191)", maxLength: 191, nullable: true),
                    By = table.Column<string>(type: "character varying(191)", maxLength: 191, nullable: false),
                    AtTicks = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConnectionScopeTests", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ConnectionScopeTests_Connection",
                table: "ConnectionScopeTests",
                column: "Connection",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ConnectionScopeTests");
        }
    }
}
