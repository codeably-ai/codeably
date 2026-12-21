using AgentSmith.Infrastructure.Persistence.Migrations.Support;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AgentSmith.Infrastructure.Persistence.SqlServer.Migrations
{
    /// <summary>
    /// 2026-12-21-20d2: a PoC's preview state moves into the table Previews — copied (<see cref="PreviewTableCopySql"/>), not
    /// moved: the six Pocs.Preview* columns stay, unmapped, because replicas of the release before still read them during the
    /// rollout. The generated drops of those columns are cut by hand; a later release drops them.
    /// </summary>
    public partial class AddPreviews : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Previews",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Kind = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    PocId = table.Column<long>(type: "bigint", nullable: true),
                    State = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    ActiveAtTicks = table.Column<long>(type: "bigint", nullable: true),
                    TemplateVersion = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    RunId = table.Column<string>(type: "nvarchar(191)", maxLength: 191, nullable: true),
                    Origin = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    Rendered = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Previews", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Previews_Pocs_PocId",
                        column: x => x.PocId,
                        principalTable: "Pocs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Previews_PocId",
                table: "Previews",
                column: "PocId",
                unique: true,
                filter: "[PocId] IS NOT NULL");

            migrationBuilder.Sql(PreviewTableCopySql.SqlServer.Up());
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(PreviewTableCopySql.SqlServer.Down());

            migrationBuilder.DropTable(
                name: "Previews");
        }
    }
}
