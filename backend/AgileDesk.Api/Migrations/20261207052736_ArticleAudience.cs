using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AgileDesk.Api.Migrations
{
    /// <inheritdoc />
    public partial class ArticleAudience : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Audience",
                table: "KbArticles",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "Internal");

            // Seeded demo Articles (no author) are public; everything else stays internal.
            migrationBuilder.Sql("UPDATE \"KbArticles\" SET \"Audience\" = 'Public' WHERE \"CreatedById\" IS NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Audience",
                table: "KbArticles");
        }
    }
}
