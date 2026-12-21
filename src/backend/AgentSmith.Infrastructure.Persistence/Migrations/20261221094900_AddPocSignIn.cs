using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AgentSmith.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPocSignIn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SignInMode",
                table: "Pocs",
                type: "TEXT",
                maxLength: 16,
                nullable: false,
                defaultValue: "tenant");

            migrationBuilder.CreateTable(
                name: "PocSignInCodes",
                columns: table => new
                {
                    CodeHash = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    PocId = table.Column<long>(type: "INTEGER", nullable: false),
                    Principal = table.Column<string>(type: "TEXT", maxLength: 191, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 191, nullable: false),
                    Email = table.Column<string>(type: "TEXT", maxLength: 191, nullable: true),
                    State = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PocSignInCodes", x => x.CodeHash);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PocSignInCodes_PocId",
                table: "PocSignInCodes",
                column: "PocId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PocSignInCodes");

            migrationBuilder.DropColumn(
                name: "SignInMode",
                table: "Pocs");
        }
    }
}
