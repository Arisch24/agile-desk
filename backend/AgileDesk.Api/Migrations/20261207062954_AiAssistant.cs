using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AgileDesk.Api.Migrations
{
    /// <inheritdoc />
    public partial class AiAssistant : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AssistantStoppedReason",
                table: "Tickets",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsAssistant",
                table: "AspNetUsers",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AssistantStoppedReason",
                table: "Tickets");

            migrationBuilder.DropColumn(
                name: "IsAssistant",
                table: "AspNetUsers");
        }
    }
}
