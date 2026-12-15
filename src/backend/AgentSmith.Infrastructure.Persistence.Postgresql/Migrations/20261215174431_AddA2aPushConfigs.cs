using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace AgentSmith.Infrastructure.Persistence.Postgresql.Migrations
{
    /// <inheritdoc />
    public partial class AddA2aPushConfigs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "A2aPushConfigs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ConfigId = table.Column<string>(type: "character varying(191)", maxLength: 191, nullable: false),
                    SessionId = table.Column<string>(type: "character varying(191)", maxLength: 191, nullable: false),
                    DialogId = table.Column<string>(type: "character varying(191)", maxLength: 191, nullable: false),
                    Url = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false),
                    AuthScheme = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    Registrant = table.Column<string>(type: "character varying(191)", maxLength: 191, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_A2aPushConfigs", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_A2aPushConfigs_SessionId_Registrant_ConfigId",
                table: "A2aPushConfigs",
                columns: new[] { "SessionId", "Registrant", "ConfigId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "A2aPushConfigs");
        }
    }
}
