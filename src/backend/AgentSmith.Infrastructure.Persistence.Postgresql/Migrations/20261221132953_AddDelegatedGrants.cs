using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace AgentSmith.Infrastructure.Persistence.Postgresql.Migrations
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
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Principal = table.Column<string>(type: "character varying(191)", maxLength: 191, nullable: false),
                    Connection = table.Column<string>(type: "character varying(191)", maxLength: 191, nullable: false),
                    PocId = table.Column<long>(type: "bigint", nullable: false),
                    AtTicks = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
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
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Principal = table.Column<string>(type: "character varying(191)", maxLength: 191, nullable: false),
                    Connection = table.Column<string>(type: "character varying(191)", maxLength: 191, nullable: false),
                    Scopes = table.Column<string>(type: "character varying(191)", maxLength: 191, nullable: false),
                    GrantedAtTicks = table.Column<long>(type: "bigint", nullable: false),
                    LastUsedAtTicks = table.Column<long>(type: "bigint", nullable: true),
                    State = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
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
