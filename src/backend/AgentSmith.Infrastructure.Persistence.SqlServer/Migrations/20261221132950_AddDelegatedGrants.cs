using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AgentSmith.Infrastructure.Persistence.SqlServer.Migrations
{
    /// <inheritdoc />
    public partial class AddDelegatedGrants : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DelegatedConsents",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Principal = table.Column<string>(type: "nvarchar(191)", maxLength: 191, nullable: false),
                    Connection = table.Column<string>(type: "nvarchar(191)", maxLength: 191, nullable: false),
                    PocId = table.Column<long>(type: "bigint", nullable: false),
                    AtTicks = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DelegatedConsents", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DelegatedGrants",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Principal = table.Column<string>(type: "nvarchar(191)", maxLength: 191, nullable: false),
                    Connection = table.Column<string>(type: "nvarchar(191)", maxLength: 191, nullable: false),
                    Scopes = table.Column<string>(type: "nvarchar(191)", maxLength: 191, nullable: false),
                    GrantedAtTicks = table.Column<long>(type: "bigint", nullable: false),
                    LastUsedAtTicks = table.Column<long>(type: "bigint", nullable: true),
                    State = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DelegatedGrants", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DelegatedConsents_PocId",
                table: "DelegatedConsents",
                column: "PocId");

            migrationBuilder.CreateIndex(
                name: "IX_DelegatedConsents_Principal_Connection_PocId",
                table: "DelegatedConsents",
                columns: new[] { "Principal", "Connection", "PocId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DelegatedGrants_Principal_Connection",
                table: "DelegatedGrants",
                columns: new[] { "Principal", "Connection" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DelegatedConsents");

            migrationBuilder.DropTable(
                name: "DelegatedGrants");
        }
    }
}
