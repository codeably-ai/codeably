using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AgentSmith.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPocAudience : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PrivacyConfirmation",
                table: "Pocs",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PocAccessRequests",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    PocId = table.Column<long>(type: "INTEGER", nullable: false),
                    Principal = table.Column<string>(type: "TEXT", maxLength: 191, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 191, nullable: false),
                    Email = table.Column<string>(type: "TEXT", maxLength: 191, nullable: true),
                    AtTicks = table.Column<long>(type: "INTEGER", nullable: false),
                    State = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PocAccessRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PocAccessRequests_Pocs_PocId",
                        column: x => x.PocId,
                        principalTable: "Pocs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PocViewers",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    PocId = table.Column<long>(type: "INTEGER", nullable: false),
                    Principal = table.Column<string>(type: "TEXT", maxLength: 191, nullable: true),
                    Email = table.Column<string>(type: "TEXT", maxLength: 191, nullable: true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 191, nullable: false),
                    AddedBy = table.Column<string>(type: "TEXT", maxLength: 191, nullable: false),
                    AddedAtTicks = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PocViewers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PocViewers_Pocs_PocId",
                        column: x => x.PocId,
                        principalTable: "Pocs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PocAccessRequests_PocId_Principal",
                table: "PocAccessRequests",
                columns: new[] { "PocId", "Principal" });

            migrationBuilder.CreateIndex(
                name: "IX_PocViewers_PocId",
                table: "PocViewers",
                column: "PocId");

            migrationBuilder.CreateIndex(
                name: "IX_PocViewers_Principal",
                table: "PocViewers",
                column: "Principal");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PocAccessRequests");

            migrationBuilder.DropTable(
                name: "PocViewers");

            migrationBuilder.DropColumn(
                name: "PrivacyConfirmation",
                table: "Pocs");
        }
    }
}
