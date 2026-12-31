using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RegLink.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAuctionModule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Auctions",
                columns: table => new
                {
                    auction_id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    tournament_id = table.Column<int>(type: "int", nullable: false),
                    title = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    starting_points = table.Column<int>(type: "int", nullable: false, defaultValue: 1000),
                    base_bid = table.Column<int>(type: "int", nullable: false, defaultValue: 10),
                    status = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false, defaultValue: "NOT_STARTED"),
                    current_lot_id = table.Column<long>(type: "bigint", nullable: true),
                    created_by = table.Column<int>(type: "int", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "datetime2(0)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Auctions", x => x.auction_id);
                    table.CheckConstraint("CK_Auctions_BaseBid", "[base_bid] >= 0");
                    table.CheckConstraint("CK_Auctions_StartingPoints", "[starting_points] >= 1");
                    table.CheckConstraint("CK_Auctions_Status", "[status] IN ('NOT_STARTED', 'LIVE', 'COMPLETED')");
                    table.ForeignKey(
                        name: "FK_Auctions_AdminUsers_created_by",
                        column: x => x.created_by,
                        principalTable: "AdminUsers",
                        principalColumn: "admin_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Auctions_Tournaments_tournament_id",
                        column: x => x.tournament_id,
                        principalTable: "Tournaments",
                        principalColumn: "tournament_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AuctionTeams",
                columns: table => new
                {
                    team_id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    auction_id = table.Column<int>(type: "int", nullable: false),
                    team_name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    captain_name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    color_hex = table.Column<string>(type: "varchar(7)", unicode: false, maxLength: 7, nullable: false, defaultValue: "#15803d"),
                    starting_points = table.Column<int>(type: "int", nullable: false),
                    remaining_points = table.Column<int>(type: "int", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "datetime2(0)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuctionTeams", x => x.team_id);
                    table.CheckConstraint("CK_AuctionTeams_RemainingPoints", "[remaining_points] >= 0");
                    table.CheckConstraint("CK_AuctionTeams_StartingPoints", "[starting_points] >= 1");
                    table.ForeignKey(
                        name: "FK_AuctionTeams_Auctions_auction_id",
                        column: x => x.auction_id,
                        principalTable: "Auctions",
                        principalColumn: "auction_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AuctionLots",
                columns: table => new
                {
                    lot_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    auction_id = table.Column<int>(type: "int", nullable: false),
                    registration_id = table.Column<long>(type: "bigint", nullable: false),
                    status = table.Column<string>(type: "varchar(16)", unicode: false, maxLength: 16, nullable: false, defaultValue: "IN_BOWL"),
                    sold_to_team_id = table.Column<int>(type: "int", nullable: true),
                    sold_price = table.Column<int>(type: "int", nullable: true),
                    sold_at_utc = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    round_number = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    sale_order = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuctionLots", x => x.lot_id);
                    table.CheckConstraint("CK_AuctionLots_RoundNumber", "[round_number] >= 1");
                    table.CheckConstraint("CK_AuctionLots_SoldPrice", "[sold_price] IS NULL OR [sold_price] >= 0");
                    table.CheckConstraint("CK_AuctionLots_Status", "[status] IN ('IN_BOWL', 'SOLD', 'UNSOLD')");
                    table.ForeignKey(
                        name: "FK_AuctionLots_AuctionTeams_sold_to_team_id",
                        column: x => x.sold_to_team_id,
                        principalTable: "AuctionTeams",
                        principalColumn: "team_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AuctionLots_Auctions_auction_id",
                        column: x => x.auction_id,
                        principalTable: "Auctions",
                        principalColumn: "auction_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AuctionLots_Registrations_registration_id",
                        column: x => x.registration_id,
                        principalTable: "Registrations",
                        principalColumn: "registration_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AuctionLots_AuctionId_Status",
                table: "AuctionLots",
                columns: new[] { "auction_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_AuctionLots_registration_id",
                table: "AuctionLots",
                column: "registration_id");

            migrationBuilder.CreateIndex(
                name: "IX_AuctionLots_sold_to_team_id",
                table: "AuctionLots",
                column: "sold_to_team_id");

            migrationBuilder.CreateIndex(
                name: "UX_AuctionLots_AuctionId_RegistrationId",
                table: "AuctionLots",
                columns: new[] { "auction_id", "registration_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Auctions_created_by",
                table: "Auctions",
                column: "created_by");

            migrationBuilder.CreateIndex(
                name: "UX_Auctions_TournamentId",
                table: "Auctions",
                column: "tournament_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_AuctionTeams_AuctionId_TeamName",
                table: "AuctionTeams",
                columns: new[] { "auction_id", "team_name" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AuctionLots");

            migrationBuilder.DropTable(
                name: "AuctionTeams");

            migrationBuilder.DropTable(
                name: "Auctions");
        }
    }
}
