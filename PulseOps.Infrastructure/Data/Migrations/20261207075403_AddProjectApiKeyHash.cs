using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PulseOps.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddProjectApiKeyHash : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ApiKeyHash",
                table: "Projects",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_Projects_ApiKeyHash",
                table: "Projects",
                column: "ApiKeyHash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Projects_ApiKeyHash",
                table: "Projects");

            migrationBuilder.DropColumn(
                name: "ApiKeyHash",
                table: "Projects");
        }
    }
}
