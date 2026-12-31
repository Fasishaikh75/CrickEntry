using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RegLink.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAuctionTeamCaptainPlayer : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "captain_registration_id",
                table: "AuctionTeams",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AuctionTeams_captain_registration_id",
                table: "AuctionTeams",
                column: "captain_registration_id");

            migrationBuilder.CreateIndex(
                name: "UX_AuctionTeams_AuctionId_CaptainRegId",
                table: "AuctionTeams",
                columns: new[] { "auction_id", "captain_registration_id" },
                unique: true,
                filter: "[captain_registration_id] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_AuctionTeams_Registrations_captain_registration_id",
                table: "AuctionTeams",
                column: "captain_registration_id",
                principalTable: "Registrations",
                principalColumn: "registration_id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AuctionTeams_Registrations_captain_registration_id",
                table: "AuctionTeams");

            migrationBuilder.DropIndex(
                name: "IX_AuctionTeams_captain_registration_id",
                table: "AuctionTeams");

            migrationBuilder.DropIndex(
                name: "UX_AuctionTeams_AuctionId_CaptainRegId",
                table: "AuctionTeams");

            migrationBuilder.DropColumn(
                name: "captain_registration_id",
                table: "AuctionTeams");
        }
    }
}
