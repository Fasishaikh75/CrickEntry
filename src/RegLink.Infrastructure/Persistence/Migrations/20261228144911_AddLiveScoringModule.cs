using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RegLink.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddLiveScoringModule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Matches",
                columns: table => new
                {
                    match_id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    tournament_id = table.Column<int>(type: "int", nullable: false),
                    title = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    public_code = table.Column<string>(type: "varchar(16)", unicode: false, maxLength: 16, nullable: false),
                    team_a_id = table.Column<int>(type: "int", nullable: false),
                    team_b_id = table.Column<int>(type: "int", nullable: false),
                    overs_per_innings = table.Column<int>(type: "int", nullable: false, defaultValue: 10),
                    venue = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    scheduled_at_utc = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    toss_winner_team_id = table.Column<int>(type: "int", nullable: true),
                    toss_decision = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: true),
                    status = table.Column<string>(type: "varchar(16)", unicode: false, maxLength: 16, nullable: false, defaultValue: "SCHEDULED"),
                    current_innings_no = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    winner_team_id = table.Column<int>(type: "int", nullable: true),
                    result_text = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    created_by = table.Column<int>(type: "int", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "datetime2(0)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Matches", x => x.match_id);
                    table.CheckConstraint("CK_Matches_CurrentInnings", "[current_innings_no] IN (1, 2)");
                    table.CheckConstraint("CK_Matches_DiffTeams", "[team_a_id] <> [team_b_id]");
                    table.CheckConstraint("CK_Matches_Overs", "[overs_per_innings] BETWEEN 1 AND 50");
                    table.CheckConstraint("CK_Matches_Status", "[status] IN ('SCHEDULED', 'LIVE', 'COMPLETED')");
                    table.CheckConstraint("CK_Matches_TossDecision", "[toss_decision] IS NULL OR [toss_decision] IN ('BAT', 'BOWL')");
                    table.ForeignKey(
                        name: "FK_Matches_AdminUsers_created_by",
                        column: x => x.created_by,
                        principalTable: "AdminUsers",
                        principalColumn: "admin_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Matches_AuctionTeams_team_a_id",
                        column: x => x.team_a_id,
                        principalTable: "AuctionTeams",
                        principalColumn: "team_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Matches_AuctionTeams_team_b_id",
                        column: x => x.team_b_id,
                        principalTable: "AuctionTeams",
                        principalColumn: "team_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Matches_AuctionTeams_toss_winner_team_id",
                        column: x => x.toss_winner_team_id,
                        principalTable: "AuctionTeams",
                        principalColumn: "team_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Matches_AuctionTeams_winner_team_id",
                        column: x => x.winner_team_id,
                        principalTable: "AuctionTeams",
                        principalColumn: "team_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Matches_Tournaments_tournament_id",
                        column: x => x.tournament_id,
                        principalTable: "Tournaments",
                        principalColumn: "tournament_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MatchInnings",
                columns: table => new
                {
                    innings_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    match_id = table.Column<int>(type: "int", nullable: false),
                    innings_no = table.Column<int>(type: "int", nullable: false),
                    batting_team_id = table.Column<int>(type: "int", nullable: false),
                    bowling_team_id = table.Column<int>(type: "int", nullable: false),
                    runs = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    wickets = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    legal_balls = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    extras = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    target_runs = table.Column<int>(type: "int", nullable: true),
                    max_wickets = table.Column<int>(type: "int", nullable: false, defaultValue: 10),
                    is_completed = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    striker_reg_id = table.Column<long>(type: "bigint", nullable: true),
                    non_striker_reg_id = table.Column<long>(type: "bigint", nullable: true),
                    bowler_reg_id = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MatchInnings", x => x.innings_id);
                    table.CheckConstraint("CK_MatchInnings_Balls", "[legal_balls] >= 0");
                    table.CheckConstraint("CK_MatchInnings_MaxWickets", "[max_wickets] BETWEEN 1 AND 15");
                    table.CheckConstraint("CK_MatchInnings_No", "[innings_no] IN (1, 2)");
                    table.CheckConstraint("CK_MatchInnings_Runs", "[runs] >= 0");
                    table.CheckConstraint("CK_MatchInnings_Wickets", "[wickets] >= 0");
                    table.ForeignKey(
                        name: "FK_MatchInnings_AuctionTeams_batting_team_id",
                        column: x => x.batting_team_id,
                        principalTable: "AuctionTeams",
                        principalColumn: "team_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MatchInnings_AuctionTeams_bowling_team_id",
                        column: x => x.bowling_team_id,
                        principalTable: "AuctionTeams",
                        principalColumn: "team_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MatchInnings_Matches_match_id",
                        column: x => x.match_id,
                        principalTable: "Matches",
                        principalColumn: "match_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MatchInnings_Registrations_bowler_reg_id",
                        column: x => x.bowler_reg_id,
                        principalTable: "Registrations",
                        principalColumn: "registration_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MatchInnings_Registrations_non_striker_reg_id",
                        column: x => x.non_striker_reg_id,
                        principalTable: "Registrations",
                        principalColumn: "registration_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MatchInnings_Registrations_striker_reg_id",
                        column: x => x.striker_reg_id,
                        principalTable: "Registrations",
                        principalColumn: "registration_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BallEvents",
                columns: table => new
                {
                    ball_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    innings_id = table.Column<long>(type: "bigint", nullable: false),
                    sequence_no = table.Column<int>(type: "int", nullable: false),
                    over_no = table.Column<int>(type: "int", nullable: false),
                    ball_in_over = table.Column<int>(type: "int", nullable: false),
                    striker_reg_id = table.Column<long>(type: "bigint", nullable: false),
                    non_striker_reg_id = table.Column<long>(type: "bigint", nullable: false),
                    bowler_reg_id = table.Column<long>(type: "bigint", nullable: false),
                    runs_off_bat = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    extra_type = table.Column<string>(type: "varchar(16)", unicode: false, maxLength: 16, nullable: false, defaultValue: "NONE"),
                    extra_runs = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    is_legal_ball = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    is_wicket = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    wicket_type = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false, defaultValue: "NONE"),
                    dismissed_reg_id = table.Column<long>(type: "bigint", nullable: true),
                    fielder_reg_id = table.Column<long>(type: "bigint", nullable: true),
                    created_at_utc = table.Column<DateTime>(type: "datetime2(0)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BallEvents", x => x.ball_id);
                    table.CheckConstraint("CK_BallEvents_ExtraRuns", "[extra_runs] BETWEEN 0 AND 12");
                    table.CheckConstraint("CK_BallEvents_ExtraType", "[extra_type] IN ('NONE', 'WIDE', 'NO_BALL', 'BYE', 'LEG_BYE')");
                    table.CheckConstraint("CK_BallEvents_RunsOffBat", "[runs_off_bat] BETWEEN 0 AND 12");
                    table.CheckConstraint("CK_BallEvents_WicketType", "[wicket_type] IN ('NONE', 'BOWLED', 'CAUGHT', 'LBW', 'RUN_OUT', 'STUMPED', 'HIT_WICKET', 'RETIRED_OUT')");
                    table.ForeignKey(
                        name: "FK_BallEvents_MatchInnings_innings_id",
                        column: x => x.innings_id,
                        principalTable: "MatchInnings",
                        principalColumn: "innings_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BallEvents_Registrations_bowler_reg_id",
                        column: x => x.bowler_reg_id,
                        principalTable: "Registrations",
                        principalColumn: "registration_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BallEvents_Registrations_dismissed_reg_id",
                        column: x => x.dismissed_reg_id,
                        principalTable: "Registrations",
                        principalColumn: "registration_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BallEvents_Registrations_fielder_reg_id",
                        column: x => x.fielder_reg_id,
                        principalTable: "Registrations",
                        principalColumn: "registration_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BallEvents_Registrations_non_striker_reg_id",
                        column: x => x.non_striker_reg_id,
                        principalTable: "Registrations",
                        principalColumn: "registration_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BallEvents_Registrations_striker_reg_id",
                        column: x => x.striker_reg_id,
                        principalTable: "Registrations",
                        principalColumn: "registration_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BallEvents_bowler_reg_id",
                table: "BallEvents",
                column: "bowler_reg_id");

            migrationBuilder.CreateIndex(
                name: "IX_BallEvents_dismissed_reg_id",
                table: "BallEvents",
                column: "dismissed_reg_id");

            migrationBuilder.CreateIndex(
                name: "IX_BallEvents_fielder_reg_id",
                table: "BallEvents",
                column: "fielder_reg_id");

            migrationBuilder.CreateIndex(
                name: "IX_BallEvents_non_striker_reg_id",
                table: "BallEvents",
                column: "non_striker_reg_id");

            migrationBuilder.CreateIndex(
                name: "IX_BallEvents_striker_reg_id",
                table: "BallEvents",
                column: "striker_reg_id");

            migrationBuilder.CreateIndex(
                name: "UX_BallEvents_InningsId_Seq",
                table: "BallEvents",
                columns: new[] { "innings_id", "sequence_no" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Matches_created_by",
                table: "Matches",
                column: "created_by");

            migrationBuilder.CreateIndex(
                name: "IX_Matches_team_a_id",
                table: "Matches",
                column: "team_a_id");

            migrationBuilder.CreateIndex(
                name: "IX_Matches_team_b_id",
                table: "Matches",
                column: "team_b_id");

            migrationBuilder.CreateIndex(
                name: "IX_Matches_toss_winner_team_id",
                table: "Matches",
                column: "toss_winner_team_id");

            migrationBuilder.CreateIndex(
                name: "IX_Matches_TournamentId_Status",
                table: "Matches",
                columns: new[] { "tournament_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_Matches_winner_team_id",
                table: "Matches",
                column: "winner_team_id");

            migrationBuilder.CreateIndex(
                name: "UX_Matches_PublicCode",
                table: "Matches",
                column: "public_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MatchInnings_batting_team_id",
                table: "MatchInnings",
                column: "batting_team_id");

            migrationBuilder.CreateIndex(
                name: "IX_MatchInnings_bowler_reg_id",
                table: "MatchInnings",
                column: "bowler_reg_id");

            migrationBuilder.CreateIndex(
                name: "IX_MatchInnings_bowling_team_id",
                table: "MatchInnings",
                column: "bowling_team_id");

            migrationBuilder.CreateIndex(
                name: "IX_MatchInnings_non_striker_reg_id",
                table: "MatchInnings",
                column: "non_striker_reg_id");

            migrationBuilder.CreateIndex(
                name: "IX_MatchInnings_striker_reg_id",
                table: "MatchInnings",
                column: "striker_reg_id");

            migrationBuilder.CreateIndex(
                name: "UX_MatchInnings_MatchId_No",
                table: "MatchInnings",
                columns: new[] { "match_id", "innings_no" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BallEvents");

            migrationBuilder.DropTable(
                name: "MatchInnings");

            migrationBuilder.DropTable(
                name: "Matches");
        }
    }
}
