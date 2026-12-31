using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RegLink.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTournamentLogoPath : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "logo_path",
                table: "Tournaments",
                type: "nvarchar(260)",
                maxLength: 260,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "logo_path",
                table: "Tournaments");
        }
    }
}
