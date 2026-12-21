using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AgentSmith.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddBranchPreviews : Migration
    {
        private static readonly string[] Columns = ["Branch", "Folder", "Key", "Project", "Repo", "Target", "Ticket"];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Branch",
                table: "Previews",
                type: "TEXT",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Folder",
                table: "Previews",
                type: "TEXT",
                maxLength: 512,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Key",
                table: "Previews",
                type: "TEXT",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Project",
                table: "Previews",
                type: "TEXT",
                maxLength: 191,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Repo",
                table: "Previews",
                type: "TEXT",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Target",
                table: "Previews",
                type: "TEXT",
                maxLength: 63,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Ticket",
                table: "Previews",
                type: "TEXT",
                maxLength: 191,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Project",
                table: "PocPreviewSlots",
                type: "TEXT",
                maxLength: 191,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Previews_Project_Ticket",
                table: "Previews",
                columns: new[] { "Project", "Ticket" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PocPreviewSlots_Project",
                table: "PocPreviewSlots",
                column: "Project",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Previews_Project_Ticket",
                table: "Previews");

            migrationBuilder.DropIndex(
                name: "IX_PocPreviewSlots_Project",
                table: "PocPreviewSlots");

            // 2026-12-20-7534j: the target models of AddPocGuardState and AddPocAudience (cut before AddPreviews) hold no
            // Previews table, so EF's SQLite table rebuild cannot drop these columns; SQLite drops them natively.
            if (migrationBuilder.ActiveProvider == "Microsoft.EntityFrameworkCore.Sqlite")
            {
                foreach (var column in Columns)
                    migrationBuilder.Sql($"ALTER TABLE \"Previews\" DROP COLUMN \"{column}\";");
                migrationBuilder.Sql("ALTER TABLE \"PocPreviewSlots\" DROP COLUMN \"Project\";");
                return;
            }
            foreach (var column in Columns)
                migrationBuilder.DropColumn(name: column, table: "Previews");
            migrationBuilder.DropColumn(name: "Project", table: "PocPreviewSlots");
        }
    }
}
