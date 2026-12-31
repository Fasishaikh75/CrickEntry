IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219154000_InitialSchema'
)
BEGIN
    CREATE TABLE [AdminUsers] (
        [admin_id] int NOT NULL IDENTITY,
        [username] nvarchar(64) NOT NULL,
        [password_hash] varchar(512) NOT NULL,
        [role] varchar(16) NOT NULL,
        [failed_attempts] int NOT NULL DEFAULT 0,
        [locked_until_utc] datetime2(0) NULL,
        [must_change_password] bit NOT NULL DEFAULT CAST(1 AS bit),
        [is_active] bit NOT NULL DEFAULT CAST(1 AS bit),
        [created_at_utc] datetime2(0) NOT NULL,
        CONSTRAINT [PK_AdminUsers] PRIMARY KEY ([admin_id]),
        CONSTRAINT [CK_AdminUsers_Role] CHECK ([role] IN ('ADMIN', 'STAFF'))
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219154000_InitialSchema'
)
BEGIN
    CREATE TABLE [Tournaments] (
        [tournament_id] int NOT NULL IDENTITY,
        [name] nvarchar(150) NOT NULL,
        [edition_number] int NOT NULL DEFAULT 1,
        [venue] nvarchar(200) NOT NULL,
        [start_date] date NULL,
        [end_date] date NULL,
        [created_at_utc] datetime2(0) NOT NULL,
        CONSTRAINT [PK_Tournaments] PRIMARY KEY ([tournament_id]),
        CONSTRAINT [CK_Tournaments_Dates] CHECK ([end_date] IS NULL OR [start_date] IS NULL OR [end_date] >= [start_date]),
        CONSTRAINT [CK_Tournaments_EditionNumber] CHECK ([edition_number] >= 1)
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219154000_InitialSchema'
)
BEGIN
    CREATE TABLE [AuditLogs] (
        [audit_id] bigint NOT NULL IDENTITY,
        [at_utc] datetime2(0) NOT NULL,
        [admin_id] int NULL,
        [action] varchar(64) NOT NULL,
        [entity_type] varchar(64) NOT NULL,
        [entity_id] varchar(64) NULL,
        [details_json] nvarchar(max) NULL,
        [ip_hash] varchar(64) NOT NULL,
        CONSTRAINT [PK_AuditLogs] PRIMARY KEY ([audit_id]),
        CONSTRAINT [FK_AuditLogs_AdminUsers_admin_id] FOREIGN KEY ([admin_id]) REFERENCES [AdminUsers] ([admin_id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219154000_InitialSchema'
)
BEGIN
    CREATE TABLE [RegistrationLinks] (
        [link_id] int NOT NULL IDENTITY,
        [tournament_id] int NOT NULL,
        [slug] varchar(20) NOT NULL,
        [title] nvarchar(150) NOT NULL,
        [details] nvarchar(max) NOT NULL,
        [banner_path] nvarchar(260) NULL,
        [opens_at_utc] datetime2(0) NULL,
        [expires_at_utc] datetime2(0) NOT NULL,
        [is_open] bit NOT NULL DEFAULT CAST(1 AS bit),
        [max_registrations] int NULL,
        [age_categories_json] nvarchar(max) NOT NULL DEFAULT N'[]',
        [age_on_date] date NULL,
        [tshirt_sizes_json] nvarchar(max) NOT NULL DEFAULT N'["XS","S","M","L","XL","XXL","3XL"]',
        [id_doc_mode] varchar(16) NOT NULL,
        [id_doc_label] nvarchar(80) NOT NULL DEFAULT N'Aadhaar card',
        [next_reg_number] int NOT NULL DEFAULT 1,
        [is_archived] bit NOT NULL DEFAULT CAST(0 AS bit),
        [purge_docs_after_days] int NULL,
        [docs_purged_at_utc] datetime2(0) NULL,
        [created_by] int NOT NULL,
        [created_at_utc] datetime2(0) NOT NULL,
        [updated_at_utc] datetime2(0) NOT NULL,
        CONSTRAINT [PK_RegistrationLinks] PRIMARY KEY ([link_id]),
        CONSTRAINT [CK_RegistrationLinks_AgeCategoriesJson] CHECK (ISJSON([age_categories_json]) = 1),
        CONSTRAINT [CK_RegistrationLinks_IdDocMode] CHECK ([id_doc_mode] IN ('REQUIRED', 'OPTIONAL', 'OFF')),
        CONSTRAINT [CK_RegistrationLinks_MaxRegistrations] CHECK ([max_registrations] IS NULL OR [max_registrations] > 0),
        CONSTRAINT [CK_RegistrationLinks_NextRegNumber] CHECK ([next_reg_number] >= 1),
        CONSTRAINT [CK_RegistrationLinks_PurgeDays] CHECK ([purge_docs_after_days] IS NULL OR [purge_docs_after_days] >= 1),
        CONSTRAINT [CK_RegistrationLinks_TshirtSizesJson] CHECK (ISJSON([tshirt_sizes_json]) = 1),
        CONSTRAINT [FK_RegistrationLinks_AdminUsers_created_by] FOREIGN KEY ([created_by]) REFERENCES [AdminUsers] ([admin_id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_RegistrationLinks_Tournaments_tournament_id] FOREIGN KEY ([tournament_id]) REFERENCES [Tournaments] ([tournament_id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219154000_InitialSchema'
)
BEGIN
    CREATE TABLE [Registrations] (
        [registration_id] bigint NOT NULL IDENTITY,
        [link_id] int NOT NULL,
        [reg_number] int NOT NULL,
        [belongs_from] nvarchar(100) NOT NULL,
        [taluka] nvarchar(100) NOT NULL,
        [full_name] nvarchar(100) NOT NULL,
        [player_role] nvarchar(20) NOT NULL,
        [date_of_birth] date NOT NULL,
        [age_category] nvarchar(60) NOT NULL,
        [played_before] bit NULL,
        [contact_no] char(10) NOT NULL,
        [has_cricheroes] bit NOT NULL,
        [cricheroes_mobile] char(10) NULL,
        [achievements] nvarchar(1000) NULL,
        [address] nvarchar(300) NOT NULL,
        [tshirt_name] nvarchar(15) NOT NULL,
        [tshirt_number] int NOT NULL,
        [tshirt_size] nvarchar(16) NOT NULL,
        [lower_waist_size] decimal(4,1) NOT NULL,
        [lower_height] decimal(4,1) NOT NULL,
        [photo_path] nvarchar(260) NOT NULL,
        [id_doc_path] nvarchar(260) NULL,
        [consent_given] bit NOT NULL,
        [consent_at_utc] datetime2(0) NOT NULL,
        [status] varchar(16) NOT NULL DEFAULT 'PENDING',
        [reviewed_by] int NULL,
        [reviewed_at_utc] datetime2(0) NULL,
        [review_reason] nvarchar(300) NULL,
        [is_deleted] bit NOT NULL DEFAULT CAST(0 AS bit),
        [submitted_at_utc] datetime2(0) NOT NULL,
        [ip_hash] varchar(64) NOT NULL,
        CONSTRAINT [PK_Registrations] PRIMARY KEY ([registration_id]),
        CONSTRAINT [CK_Registrations_LowerHeight] CHECK ([lower_height] BETWEEN 25 AND 50),
        CONSTRAINT [CK_Registrations_LowerWaistSize] CHECK ([lower_waist_size] BETWEEN 20 AND 60),
        CONSTRAINT [CK_Registrations_PlayerRole] CHECK ([player_role] IN ('Batsman', 'Bowler', 'All-Rounder', 'Wicket-Keeper')),
        CONSTRAINT [CK_Registrations_Status] CHECK ([status] IN ('PENDING', 'APPROVED', 'REJECTED')),
        CONSTRAINT [CK_Registrations_TshirtNumber] CHECK ([tshirt_number] BETWEEN 0 AND 999),
        CONSTRAINT [FK_Registrations_AdminUsers_reviewed_by] FOREIGN KEY ([reviewed_by]) REFERENCES [AdminUsers] ([admin_id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Registrations_RegistrationLinks_link_id] FOREIGN KEY ([link_id]) REFERENCES [RegistrationLinks] ([link_id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219154000_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [UX_AdminUsers_Username] ON [AdminUsers] ([username]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219154000_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_AuditLogs_admin_id] ON [AuditLogs] ([admin_id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219154000_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_AuditLogs_AtUtc] ON [AuditLogs] ([at_utc]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219154000_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_RegistrationLinks_created_by] ON [RegistrationLinks] ([created_by]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219154000_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_RegistrationLinks_ExpiresAtUtc] ON [RegistrationLinks] ([expires_at_utc]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219154000_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_RegistrationLinks_TournamentId] ON [RegistrationLinks] ([tournament_id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219154000_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [UX_RegistrationLinks_Slug] ON [RegistrationLinks] ([slug]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219154000_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_Registrations_LinkId_Status] ON [Registrations] ([link_id], [status]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219154000_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_Registrations_reviewed_by] ON [Registrations] ([reviewed_by]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219154000_InitialSchema'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_Registrations_LinkId_ContactNo_Active] ON [Registrations] ([link_id], [contact_no]) WHERE [is_deleted] = 0');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219154000_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Registrations_LinkId_RegNumber] ON [Registrations] ([link_id], [reg_number]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219154000_InitialSchema'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261219154000_InitialSchema', N'8.0.22');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226150721_AddTournamentLogoPath'
)
BEGIN
    ALTER TABLE [Tournaments] ADD [logo_path] nvarchar(260) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226150721_AddTournamentLogoPath'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261226150721_AddTournamentLogoPath', N'8.0.22');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226152951_AddAuctionModule'
)
BEGIN
    CREATE TABLE [Auctions] (
        [auction_id] int NOT NULL IDENTITY,
        [tournament_id] int NOT NULL,
        [title] nvarchar(150) NOT NULL,
        [starting_points] int NOT NULL DEFAULT 1000,
        [base_bid] int NOT NULL DEFAULT 10,
        [status] varchar(20) NOT NULL DEFAULT 'NOT_STARTED',
        [current_lot_id] bigint NULL,
        [created_by] int NOT NULL,
        [created_at_utc] datetime2(0) NOT NULL,
        [updated_at_utc] datetime2(0) NOT NULL,
        CONSTRAINT [PK_Auctions] PRIMARY KEY ([auction_id]),
        CONSTRAINT [CK_Auctions_BaseBid] CHECK ([base_bid] >= 0),
        CONSTRAINT [CK_Auctions_StartingPoints] CHECK ([starting_points] >= 1),
        CONSTRAINT [CK_Auctions_Status] CHECK ([status] IN ('NOT_STARTED', 'LIVE', 'COMPLETED')),
        CONSTRAINT [FK_Auctions_AdminUsers_created_by] FOREIGN KEY ([created_by]) REFERENCES [AdminUsers] ([admin_id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Auctions_Tournaments_tournament_id] FOREIGN KEY ([tournament_id]) REFERENCES [Tournaments] ([tournament_id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226152951_AddAuctionModule'
)
BEGIN
    CREATE TABLE [AuctionTeams] (
        [team_id] int NOT NULL IDENTITY,
        [auction_id] int NOT NULL,
        [team_name] nvarchar(100) NOT NULL,
        [captain_name] nvarchar(100) NOT NULL,
        [color_hex] varchar(7) NOT NULL DEFAULT '#15803d',
        [starting_points] int NOT NULL,
        [remaining_points] int NOT NULL,
        [created_at_utc] datetime2(0) NOT NULL,
        CONSTRAINT [PK_AuctionTeams] PRIMARY KEY ([team_id]),
        CONSTRAINT [CK_AuctionTeams_RemainingPoints] CHECK ([remaining_points] >= 0),
        CONSTRAINT [CK_AuctionTeams_StartingPoints] CHECK ([starting_points] >= 1),
        CONSTRAINT [FK_AuctionTeams_Auctions_auction_id] FOREIGN KEY ([auction_id]) REFERENCES [Auctions] ([auction_id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226152951_AddAuctionModule'
)
BEGIN
    CREATE TABLE [AuctionLots] (
        [lot_id] bigint NOT NULL IDENTITY,
        [auction_id] int NOT NULL,
        [registration_id] bigint NOT NULL,
        [status] varchar(16) NOT NULL DEFAULT 'IN_BOWL',
        [sold_to_team_id] int NULL,
        [sold_price] int NULL,
        [sold_at_utc] datetime2(0) NULL,
        [round_number] int NOT NULL DEFAULT 1,
        [sale_order] int NULL,
        CONSTRAINT [PK_AuctionLots] PRIMARY KEY ([lot_id]),
        CONSTRAINT [CK_AuctionLots_RoundNumber] CHECK ([round_number] >= 1),
        CONSTRAINT [CK_AuctionLots_SoldPrice] CHECK ([sold_price] IS NULL OR [sold_price] >= 0),
        CONSTRAINT [CK_AuctionLots_Status] CHECK ([status] IN ('IN_BOWL', 'SOLD', 'UNSOLD')),
        CONSTRAINT [FK_AuctionLots_AuctionTeams_sold_to_team_id] FOREIGN KEY ([sold_to_team_id]) REFERENCES [AuctionTeams] ([team_id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AuctionLots_Auctions_auction_id] FOREIGN KEY ([auction_id]) REFERENCES [Auctions] ([auction_id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AuctionLots_Registrations_registration_id] FOREIGN KEY ([registration_id]) REFERENCES [Registrations] ([registration_id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226152951_AddAuctionModule'
)
BEGIN
    CREATE INDEX [IX_AuctionLots_AuctionId_Status] ON [AuctionLots] ([auction_id], [status]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226152951_AddAuctionModule'
)
BEGIN
    CREATE INDEX [IX_AuctionLots_registration_id] ON [AuctionLots] ([registration_id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226152951_AddAuctionModule'
)
BEGIN
    CREATE INDEX [IX_AuctionLots_sold_to_team_id] ON [AuctionLots] ([sold_to_team_id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226152951_AddAuctionModule'
)
BEGIN
    CREATE UNIQUE INDEX [UX_AuctionLots_AuctionId_RegistrationId] ON [AuctionLots] ([auction_id], [registration_id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226152951_AddAuctionModule'
)
BEGIN
    CREATE INDEX [IX_Auctions_created_by] ON [Auctions] ([created_by]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226152951_AddAuctionModule'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Auctions_TournamentId] ON [Auctions] ([tournament_id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226152951_AddAuctionModule'
)
BEGIN
    CREATE UNIQUE INDEX [UX_AuctionTeams_AuctionId_TeamName] ON [AuctionTeams] ([auction_id], [team_name]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226152951_AddAuctionModule'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261226152951_AddAuctionModule', N'8.0.22');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226153709_AddAuctionTeamCaptainPlayer'
)
BEGIN
    ALTER TABLE [AuctionTeams] ADD [captain_registration_id] bigint NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226153709_AddAuctionTeamCaptainPlayer'
)
BEGIN
    CREATE INDEX [IX_AuctionTeams_captain_registration_id] ON [AuctionTeams] ([captain_registration_id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226153709_AddAuctionTeamCaptainPlayer'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_AuctionTeams_AuctionId_CaptainRegId] ON [AuctionTeams] ([auction_id], [captain_registration_id]) WHERE [captain_registration_id] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226153709_AddAuctionTeamCaptainPlayer'
)
BEGIN
    ALTER TABLE [AuctionTeams] ADD CONSTRAINT [FK_AuctionTeams_Registrations_captain_registration_id] FOREIGN KEY ([captain_registration_id]) REFERENCES [Registrations] ([registration_id]) ON DELETE NO ACTION;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226153709_AddAuctionTeamCaptainPlayer'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261226153709_AddAuctionTeamCaptainPlayer', N'8.0.22');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228144911_AddLiveScoringModule'
)
BEGIN
    CREATE TABLE [Matches] (
        [match_id] int NOT NULL IDENTITY,
        [tournament_id] int NOT NULL,
        [title] nvarchar(150) NOT NULL,
        [public_code] varchar(16) NOT NULL,
        [team_a_id] int NOT NULL,
        [team_b_id] int NOT NULL,
        [overs_per_innings] int NOT NULL DEFAULT 10,
        [venue] nvarchar(160) NOT NULL,
        [scheduled_at_utc] datetime2(0) NULL,
        [toss_winner_team_id] int NULL,
        [toss_decision] varchar(10) NULL,
        [status] varchar(16) NOT NULL DEFAULT 'SCHEDULED',
        [current_innings_no] int NOT NULL DEFAULT 1,
        [winner_team_id] int NULL,
        [result_text] nvarchar(200) NULL,
        [created_by] int NOT NULL,
        [created_at_utc] datetime2(0) NOT NULL,
        [updated_at_utc] datetime2(0) NOT NULL,
        CONSTRAINT [PK_Matches] PRIMARY KEY ([match_id]),
        CONSTRAINT [CK_Matches_CurrentInnings] CHECK ([current_innings_no] IN (1, 2)),
        CONSTRAINT [CK_Matches_DiffTeams] CHECK ([team_a_id] <> [team_b_id]),
        CONSTRAINT [CK_Matches_Overs] CHECK ([overs_per_innings] BETWEEN 1 AND 50),
        CONSTRAINT [CK_Matches_Status] CHECK ([status] IN ('SCHEDULED', 'LIVE', 'COMPLETED')),
        CONSTRAINT [CK_Matches_TossDecision] CHECK ([toss_decision] IS NULL OR [toss_decision] IN ('BAT', 'BOWL')),
        CONSTRAINT [FK_Matches_AdminUsers_created_by] FOREIGN KEY ([created_by]) REFERENCES [AdminUsers] ([admin_id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Matches_AuctionTeams_team_a_id] FOREIGN KEY ([team_a_id]) REFERENCES [AuctionTeams] ([team_id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Matches_AuctionTeams_team_b_id] FOREIGN KEY ([team_b_id]) REFERENCES [AuctionTeams] ([team_id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Matches_AuctionTeams_toss_winner_team_id] FOREIGN KEY ([toss_winner_team_id]) REFERENCES [AuctionTeams] ([team_id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Matches_AuctionTeams_winner_team_id] FOREIGN KEY ([winner_team_id]) REFERENCES [AuctionTeams] ([team_id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Matches_Tournaments_tournament_id] FOREIGN KEY ([tournament_id]) REFERENCES [Tournaments] ([tournament_id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228144911_AddLiveScoringModule'
)
BEGIN
    CREATE TABLE [MatchInnings] (
        [innings_id] bigint NOT NULL IDENTITY,
        [match_id] int NOT NULL,
        [innings_no] int NOT NULL,
        [batting_team_id] int NOT NULL,
        [bowling_team_id] int NOT NULL,
        [runs] int NOT NULL DEFAULT 0,
        [wickets] int NOT NULL DEFAULT 0,
        [legal_balls] int NOT NULL DEFAULT 0,
        [extras] int NOT NULL DEFAULT 0,
        [target_runs] int NULL,
        [max_wickets] int NOT NULL DEFAULT 10,
        [is_completed] bit NOT NULL DEFAULT CAST(0 AS bit),
        [striker_reg_id] bigint NULL,
        [non_striker_reg_id] bigint NULL,
        [bowler_reg_id] bigint NULL,
        CONSTRAINT [PK_MatchInnings] PRIMARY KEY ([innings_id]),
        CONSTRAINT [CK_MatchInnings_Balls] CHECK ([legal_balls] >= 0),
        CONSTRAINT [CK_MatchInnings_MaxWickets] CHECK ([max_wickets] BETWEEN 1 AND 15),
        CONSTRAINT [CK_MatchInnings_No] CHECK ([innings_no] IN (1, 2)),
        CONSTRAINT [CK_MatchInnings_Runs] CHECK ([runs] >= 0),
        CONSTRAINT [CK_MatchInnings_Wickets] CHECK ([wickets] >= 0),
        CONSTRAINT [FK_MatchInnings_AuctionTeams_batting_team_id] FOREIGN KEY ([batting_team_id]) REFERENCES [AuctionTeams] ([team_id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MatchInnings_AuctionTeams_bowling_team_id] FOREIGN KEY ([bowling_team_id]) REFERENCES [AuctionTeams] ([team_id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MatchInnings_Matches_match_id] FOREIGN KEY ([match_id]) REFERENCES [Matches] ([match_id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MatchInnings_Registrations_bowler_reg_id] FOREIGN KEY ([bowler_reg_id]) REFERENCES [Registrations] ([registration_id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MatchInnings_Registrations_non_striker_reg_id] FOREIGN KEY ([non_striker_reg_id]) REFERENCES [Registrations] ([registration_id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MatchInnings_Registrations_striker_reg_id] FOREIGN KEY ([striker_reg_id]) REFERENCES [Registrations] ([registration_id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228144911_AddLiveScoringModule'
)
BEGIN
    CREATE TABLE [BallEvents] (
        [ball_id] bigint NOT NULL IDENTITY,
        [innings_id] bigint NOT NULL,
        [sequence_no] int NOT NULL,
        [over_no] int NOT NULL,
        [ball_in_over] int NOT NULL,
        [striker_reg_id] bigint NOT NULL,
        [non_striker_reg_id] bigint NOT NULL,
        [bowler_reg_id] bigint NOT NULL,
        [runs_off_bat] int NOT NULL DEFAULT 0,
        [extra_type] varchar(16) NOT NULL DEFAULT 'NONE',
        [extra_runs] int NOT NULL DEFAULT 0,
        [is_legal_ball] bit NOT NULL DEFAULT CAST(1 AS bit),
        [is_wicket] bit NOT NULL DEFAULT CAST(0 AS bit),
        [wicket_type] varchar(20) NOT NULL DEFAULT 'NONE',
        [dismissed_reg_id] bigint NULL,
        [fielder_reg_id] bigint NULL,
        [created_at_utc] datetime2(0) NOT NULL,
        CONSTRAINT [PK_BallEvents] PRIMARY KEY ([ball_id]),
        CONSTRAINT [CK_BallEvents_ExtraRuns] CHECK ([extra_runs] BETWEEN 0 AND 12),
        CONSTRAINT [CK_BallEvents_ExtraType] CHECK ([extra_type] IN ('NONE', 'WIDE', 'NO_BALL', 'BYE', 'LEG_BYE')),
        CONSTRAINT [CK_BallEvents_RunsOffBat] CHECK ([runs_off_bat] BETWEEN 0 AND 12),
        CONSTRAINT [CK_BallEvents_WicketType] CHECK ([wicket_type] IN ('NONE', 'BOWLED', 'CAUGHT', 'LBW', 'RUN_OUT', 'STUMPED', 'HIT_WICKET', 'RETIRED_OUT')),
        CONSTRAINT [FK_BallEvents_MatchInnings_innings_id] FOREIGN KEY ([innings_id]) REFERENCES [MatchInnings] ([innings_id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_BallEvents_Registrations_bowler_reg_id] FOREIGN KEY ([bowler_reg_id]) REFERENCES [Registrations] ([registration_id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_BallEvents_Registrations_dismissed_reg_id] FOREIGN KEY ([dismissed_reg_id]) REFERENCES [Registrations] ([registration_id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_BallEvents_Registrations_fielder_reg_id] FOREIGN KEY ([fielder_reg_id]) REFERENCES [Registrations] ([registration_id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_BallEvents_Registrations_non_striker_reg_id] FOREIGN KEY ([non_striker_reg_id]) REFERENCES [Registrations] ([registration_id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_BallEvents_Registrations_striker_reg_id] FOREIGN KEY ([striker_reg_id]) REFERENCES [Registrations] ([registration_id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228144911_AddLiveScoringModule'
)
BEGIN
    CREATE INDEX [IX_BallEvents_bowler_reg_id] ON [BallEvents] ([bowler_reg_id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228144911_AddLiveScoringModule'
)
BEGIN
    CREATE INDEX [IX_BallEvents_dismissed_reg_id] ON [BallEvents] ([dismissed_reg_id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228144911_AddLiveScoringModule'
)
BEGIN
    CREATE INDEX [IX_BallEvents_fielder_reg_id] ON [BallEvents] ([fielder_reg_id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228144911_AddLiveScoringModule'
)
BEGIN
    CREATE INDEX [IX_BallEvents_non_striker_reg_id] ON [BallEvents] ([non_striker_reg_id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228144911_AddLiveScoringModule'
)
BEGIN
    CREATE INDEX [IX_BallEvents_striker_reg_id] ON [BallEvents] ([striker_reg_id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228144911_AddLiveScoringModule'
)
BEGIN
    CREATE UNIQUE INDEX [UX_BallEvents_InningsId_Seq] ON [BallEvents] ([innings_id], [sequence_no]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228144911_AddLiveScoringModule'
)
BEGIN
    CREATE INDEX [IX_Matches_created_by] ON [Matches] ([created_by]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228144911_AddLiveScoringModule'
)
BEGIN
    CREATE INDEX [IX_Matches_team_a_id] ON [Matches] ([team_a_id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228144911_AddLiveScoringModule'
)
BEGIN
    CREATE INDEX [IX_Matches_team_b_id] ON [Matches] ([team_b_id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228144911_AddLiveScoringModule'
)
BEGIN
    CREATE INDEX [IX_Matches_toss_winner_team_id] ON [Matches] ([toss_winner_team_id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228144911_AddLiveScoringModule'
)
BEGIN
    CREATE INDEX [IX_Matches_TournamentId_Status] ON [Matches] ([tournament_id], [status]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228144911_AddLiveScoringModule'
)
BEGIN
    CREATE INDEX [IX_Matches_winner_team_id] ON [Matches] ([winner_team_id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228144911_AddLiveScoringModule'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Matches_PublicCode] ON [Matches] ([public_code]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228144911_AddLiveScoringModule'
)
BEGIN
    CREATE INDEX [IX_MatchInnings_batting_team_id] ON [MatchInnings] ([batting_team_id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228144911_AddLiveScoringModule'
)
BEGIN
    CREATE INDEX [IX_MatchInnings_bowler_reg_id] ON [MatchInnings] ([bowler_reg_id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228144911_AddLiveScoringModule'
)
BEGIN
    CREATE INDEX [IX_MatchInnings_bowling_team_id] ON [MatchInnings] ([bowling_team_id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228144911_AddLiveScoringModule'
)
BEGIN
    CREATE INDEX [IX_MatchInnings_non_striker_reg_id] ON [MatchInnings] ([non_striker_reg_id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228144911_AddLiveScoringModule'
)
BEGIN
    CREATE INDEX [IX_MatchInnings_striker_reg_id] ON [MatchInnings] ([striker_reg_id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228144911_AddLiveScoringModule'
)
BEGIN
    CREATE UNIQUE INDEX [UX_MatchInnings_MatchId_No] ON [MatchInnings] ([match_id], [innings_no]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228144911_AddLiveScoringModule'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261228144911_AddLiveScoringModule', N'8.0.22');
END;
GO

COMMIT;
GO

