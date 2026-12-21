using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AgentSmith.Infrastructure.Persistence.SqlServer.Migrations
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
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PocId = table.Column<long>(type: "bigint", nullable: false),
                    Connection = table.Column<string>(type: "nvarchar(191)", maxLength: 191, nullable: false),
                    AssignedBy = table.Column<string>(type: "nvarchar(191)", maxLength: 191, nullable: false),
                    AssignedAtTicks = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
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
