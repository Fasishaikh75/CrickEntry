using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RegLink.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AdminUsers",
                columns: table => new
                {
                    admin_id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    username = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    password_hash = table.Column<string>(type: "varchar(512)", unicode: false, maxLength: 512, nullable: false),
                    role = table.Column<string>(type: "varchar(16)", unicode: false, maxLength: 16, nullable: false),
                    failed_attempts = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    locked_until_utc = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    must_change_password = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    is_active = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    created_at_utc = table.Column<DateTime>(type: "datetime2(0)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdminUsers", x => x.admin_id);
                    table.CheckConstraint("CK_AdminUsers_Role", "[role] IN ('ADMIN', 'STAFF')");
                });

            migrationBuilder.CreateTable(
                name: "Tournaments",
                columns: table => new
                {
                    tournament_id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    edition_number = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    venue = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    start_date = table.Column<DateOnly>(type: "date", nullable: true),
                    end_date = table.Column<DateOnly>(type: "date", nullable: true),
                    created_at_utc = table.Column<DateTime>(type: "datetime2(0)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tournaments", x => x.tournament_id);
                    table.CheckConstraint("CK_Tournaments_Dates", "[end_date] IS NULL OR [start_date] IS NULL OR [end_date] >= [start_date]");
                    table.CheckConstraint("CK_Tournaments_EditionNumber", "[edition_number] >= 1");
                });

            migrationBuilder.CreateTable(
                name: "AuditLogs",
                columns: table => new
                {
                    audit_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    at_utc = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    admin_id = table.Column<int>(type: "int", nullable: true),
                    action = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    entity_type = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    entity_id = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: true),
                    details_json = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ip_hash = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditLogs", x => x.audit_id);
                    table.ForeignKey(
                        name: "FK_AuditLogs_AdminUsers_admin_id",
                        column: x => x.admin_id,
                        principalTable: "AdminUsers",
                        principalColumn: "admin_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RegistrationLinks",
                columns: table => new
                {
                    link_id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    tournament_id = table.Column<int>(type: "int", nullable: false),
                    slug = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    title = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    details = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    banner_path = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: true),
                    opens_at_utc = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    expires_at_utc = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    is_open = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    max_registrations = table.Column<int>(type: "int", nullable: true),
                    age_categories_json = table.Column<string>(type: "nvarchar(max)", nullable: false, defaultValue: "[]"),
                    age_on_date = table.Column<DateOnly>(type: "date", nullable: true),
                    tshirt_sizes_json = table.Column<string>(type: "nvarchar(max)", nullable: false, defaultValue: "[\"XS\",\"S\",\"M\",\"L\",\"XL\",\"XXL\",\"3XL\"]"),
                    id_doc_mode = table.Column<string>(type: "varchar(16)", unicode: false, maxLength: 16, nullable: false),
                    id_doc_label = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false, defaultValue: "Aadhaar card"),
                    next_reg_number = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    is_archived = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    purge_docs_after_days = table.Column<int>(type: "int", nullable: true),
                    docs_purged_at_utc = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    created_by = table.Column<int>(type: "int", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "datetime2(0)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegistrationLinks", x => x.link_id);
                    table.CheckConstraint("CK_RegistrationLinks_AgeCategoriesJson", "ISJSON([age_categories_json]) = 1");
                    table.CheckConstraint("CK_RegistrationLinks_IdDocMode", "[id_doc_mode] IN ('REQUIRED', 'OPTIONAL', 'OFF')");
                    table.CheckConstraint("CK_RegistrationLinks_MaxRegistrations", "[max_registrations] IS NULL OR [max_registrations] > 0");
                    table.CheckConstraint("CK_RegistrationLinks_NextRegNumber", "[next_reg_number] >= 1");
                    table.CheckConstraint("CK_RegistrationLinks_PurgeDays", "[purge_docs_after_days] IS NULL OR [purge_docs_after_days] >= 1");
                    table.CheckConstraint("CK_RegistrationLinks_TshirtSizesJson", "ISJSON([tshirt_sizes_json]) = 1");
                    table.ForeignKey(
                        name: "FK_RegistrationLinks_AdminUsers_created_by",
                        column: x => x.created_by,
                        principalTable: "AdminUsers",
                        principalColumn: "admin_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RegistrationLinks_Tournaments_tournament_id",
                        column: x => x.tournament_id,
                        principalTable: "Tournaments",
                        principalColumn: "tournament_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Registrations",
                columns: table => new
                {
                    registration_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    link_id = table.Column<int>(type: "int", nullable: false),
                    reg_number = table.Column<int>(type: "int", nullable: false),
                    belongs_from = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    taluka = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    full_name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    player_role = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    date_of_birth = table.Column<DateOnly>(type: "date", nullable: false),
                    age_category = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    played_before = table.Column<bool>(type: "bit", nullable: true),
                    contact_no = table.Column<string>(type: "char(10)", unicode: false, fixedLength: true, nullable: false),
                    has_cricheroes = table.Column<bool>(type: "bit", nullable: false),
                    cricheroes_mobile = table.Column<string>(type: "char(10)", unicode: false, fixedLength: true, nullable: true),
                    achievements = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    address = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    tshirt_name = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: false),
                    tshirt_number = table.Column<int>(type: "int", nullable: false),
                    tshirt_size = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    lower_waist_size = table.Column<decimal>(type: "decimal(4,1)", nullable: false),
                    lower_height = table.Column<decimal>(type: "decimal(4,1)", nullable: false),
                    photo_path = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    id_doc_path = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: true),
                    consent_given = table.Column<bool>(type: "bit", nullable: false),
                    consent_at_utc = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    status = table.Column<string>(type: "varchar(16)", unicode: false, maxLength: 16, nullable: false, defaultValue: "PENDING"),
                    reviewed_by = table.Column<int>(type: "int", nullable: true),
                    reviewed_at_utc = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    review_reason = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    is_deleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    submitted_at_utc = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    ip_hash = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Registrations", x => x.registration_id);
                    table.CheckConstraint("CK_Registrations_LowerHeight", "[lower_height] BETWEEN 25 AND 50");
                    table.CheckConstraint("CK_Registrations_LowerWaistSize", "[lower_waist_size] BETWEEN 20 AND 60");
                    table.CheckConstraint("CK_Registrations_PlayerRole", "[player_role] IN ('Batsman', 'Bowler', 'All-Rounder', 'Wicket-Keeper')");
                    table.CheckConstraint("CK_Registrations_Status", "[status] IN ('PENDING', 'APPROVED', 'REJECTED')");
                    table.CheckConstraint("CK_Registrations_TshirtNumber", "[tshirt_number] BETWEEN 0 AND 999");
                    table.ForeignKey(
                        name: "FK_Registrations_AdminUsers_reviewed_by",
                        column: x => x.reviewed_by,
                        principalTable: "AdminUsers",
                        principalColumn: "admin_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Registrations_RegistrationLinks_link_id",
                        column: x => x.link_id,
                        principalTable: "RegistrationLinks",
                        principalColumn: "link_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "UX_AdminUsers_Username",
                table: "AdminUsers",
                column: "username",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_admin_id",
                table: "AuditLogs",
                column: "admin_id");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_AtUtc",
                table: "AuditLogs",
                column: "at_utc");

            migrationBuilder.CreateIndex(
                name: "IX_RegistrationLinks_created_by",
                table: "RegistrationLinks",
                column: "created_by");

            migrationBuilder.CreateIndex(
                name: "IX_RegistrationLinks_ExpiresAtUtc",
                table: "RegistrationLinks",
                column: "expires_at_utc");

            migrationBuilder.CreateIndex(
                name: "IX_RegistrationLinks_TournamentId",
                table: "RegistrationLinks",
                column: "tournament_id");

            migrationBuilder.CreateIndex(
                name: "UX_RegistrationLinks_Slug",
                table: "RegistrationLinks",
                column: "slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Registrations_LinkId_Status",
                table: "Registrations",
                columns: new[] { "link_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_Registrations_reviewed_by",
                table: "Registrations",
                column: "reviewed_by");

            migrationBuilder.CreateIndex(
                name: "UX_Registrations_LinkId_ContactNo_Active",
                table: "Registrations",
                columns: new[] { "link_id", "contact_no" },
                unique: true,
                filter: "[is_deleted] = 0");

            migrationBuilder.CreateIndex(
                name: "UX_Registrations_LinkId_RegNumber",
                table: "Registrations",
                columns: new[] { "link_id", "reg_number" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AuditLogs");

            migrationBuilder.DropTable(
                name: "Registrations");

            migrationBuilder.DropTable(
                name: "RegistrationLinks");

            migrationBuilder.DropTable(
                name: "AdminUsers");

            migrationBuilder.DropTable(
                name: "Tournaments");
        }
    }
}
