using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace AgentSmith.Infrastructure.Persistence.Postgresql.Migrations
{
    /// <inheritdoc />
    public partial class AddPocConnections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PocConnections",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PocId = table.Column<long>(type: "bigint", nullable: false),
                    Connection = table.Column<string>(type: "character varying(191)", maxLength: 191, nullable: false),
                    AssignedBy = table.Column<string>(type: "character varying(191)", maxLength: 191, nullable: false),
                    AssignedAtTicks = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PocConnections", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PocConnections_Connection",
                table: "PocConnections",
                column: "Connection");

            migrationBuilder.CreateIndex(
                name: "IX_PocConnections_PocId_Connection",
                table: "PocConnections",
                columns: new[] { "PocId", "Connection" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PocConnections");
        }
    }
}
