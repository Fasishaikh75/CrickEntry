-- CricEntry (RegLink) — Live Auction Test Seed Data
-- Creates 1 tournament ("SK Premier League 2027"), 1 link (slug: SKPL2027T1),
-- 40 APPROVED players with matching avatar photos, 1 LIVE auction,
-- 3 teams with 3 captains picked directly from those approved players,
-- and puts the remaining 37 players into the chit bowl.
-- Prerequisites: schema-idempotent.sql applied AND at least 1 AdminUser exists.

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @AdminId INT = (SELECT TOP 1 [admin_id] FROM [AdminUsers] ORDER BY [admin_id]);
IF @AdminId IS NULL
BEGIN
    RAISERROR('No AdminUsers found. Run the app once with SeedAdmin configured first.', 16, 1);
    RETURN;
END;

IF EXISTS (SELECT 1 FROM [RegistrationLinks] WHERE [slug] = 'SKPL2027T1')
BEGIN
    SELECT a.[auction_id], t.[tournament_id], t.[name] AS tournament_name, a.[status],
           (SELECT COUNT(*) FROM [Registrations] r WHERE r.[link_id] = l.[link_id] AND r.[is_deleted] = 0) AS total_players,
           (SELECT COUNT(*) FROM [AuctionTeams] tm WHERE tm.[auction_id] = a.[auction_id]) AS total_teams,
           (SELECT COUNT(*) FROM [AuctionLots] lt WHERE lt.[auction_id] = a.[auction_id] AND lt.[status] = 'IN_BOWL') AS in_bowl,
           (SELECT COUNT(*) FROM [AuctionLots] lt WHERE lt.[auction_id] = a.[auction_id] AND lt.[status] = 'SOLD') AS sold_incl_captains
    FROM [RegistrationLinks] l
    JOIN [Tournaments] t ON t.[tournament_id] = l.[tournament_id]
    LEFT JOIN [Auctions] a ON a.[tournament_id] = t.[tournament_id]
    WHERE l.[slug] = 'SKPL2027T1';
    PRINT 'SKPL2027T1 already exists. Skipping insert.';
    RETURN;
END;

BEGIN TRANSACTION;

DECLARE @NowUtc DATETIME2(0) = SYSUTCDATETIME();
DECLARE @ExpiresUtc DATETIME2(0) = DATEADD(DAY, 21, @NowUtc);

-- 1. Tournament
INSERT INTO [Tournaments] ([name], [edition_number], [venue], [start_date], [end_date], [logo_path], [created_at_utc])
VALUES (N'SK Premier League 2027', 1, N'SK Cricket Stadium, Pune', '2027-01-15', '2027-01-20', N'banners/skpl2027_logo.jpg', @NowUtc);
DECLARE @TournamentId INT = SCOPE_IDENTITY();

-- 2. Registration Link
INSERT INTO [RegistrationLinks]
    ([tournament_id], [slug], [title], [details], [banner_path], [expires_at_utc], [is_open], [max_registrations],
     [age_categories_json], [age_on_date], [tshirt_sizes_json], [id_doc_mode], [id_doc_label],
     [next_reg_number], [is_archived], [created_by], [created_at_utc], [updated_at_utc])
VALUES
    (@TournamentId, 'SKPL2027T1', N'SK Premier League 2027 — Player Registration',
     N'Entry Fee: Rs. 500 per player' + CHAR(10) + N'Venue: SK Cricket Stadium, Pune' + CHAR(10) + N'Live Chit/Bowl Auction with 3 Franchise Captains' + CHAR(10) + N'Organized by SK Solutions',
     N'banners/skpl2027_logo.jpg', @ExpiresUtc, 1, 100,
     N'[{"name":"Under-21","minAge":14,"maxAge":21},{"name":"Open","minAge":22,"maxAge":35},{"name":"Veterans","minAge":36,"maxAge":60}]',
     '2027-01-15', N'["S","M","L","XL","XXL","3XL"]', 'OFF', N'Aadhaar card',
     41, 0, @AdminId, @NowUtc, @NowUtc);
DECLARE @LinkId INT = SCOPE_IDENTITY();

-- 3. 40 Approved Players (REG-0001..REG-0040)
INSERT INTO [Registrations]
    ([link_id],[reg_number],[belongs_from],[taluka],[full_name],[player_role],[date_of_birth],[age_category],[played_before],
     [contact_no],[has_cricheroes],[cricheroes_mobile],[achievements],[address],[tshirt_name],[tshirt_number],[tshirt_size],
     [lower_waist_size],[lower_height],[photo_path],[id_doc_path],[consent_given],[consent_at_utc],[status],[reviewed_by],[reviewed_at_utc],[is_deleted],[submitted_at_utc],[ip_hash])
VALUES
    (@LinkId, 1, N'Pune',        N'Pune',        N'Rohit Deshmukh',    N'Batsman',       '1996-03-14', N'Open',     NULL, '9890000001', 1, '9890000001', N'Captain & Top Scorer 2026 (412 runs)', N'FC Road, Shivajinagar, Pune',     N'ROHIT D',    7,  N'L',   33.0, 41.0, N'photos/skpl_p01.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl'),
    (@LinkId, 2, N'Baramati',    N'Baramati',    N'Vikram Pawar',      N'All-Rounder',   '1995-07-22', N'Open',     NULL, '9890000002', 1, '9890000002', N'Player of the Tournament 2026',        N'Station Road, Baramati',          N'VIKRAM',     18, N'L',   34.0, 41.0, N'photos/skpl_p02.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl'),
    (@LinkId, 3, N'Satara',      N'Satara',      N'Sagar Jadhav',      N'Bowler',        '1997-11-05', N'Open',     NULL, '9890000003', 1, '9890000003', N'Purple Cap 2026 (19 wickets)',         N'Powai Naka, Satara',              N'SAGAR',      99, N'M',   32.0, 40.0, N'photos/skpl_p03.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl'),
    (@LinkId, 4, N'Kolhapur',    N'Kolhapur',    N'Akshay Kulkarni',   N'Batsman',       '1999-01-19', N'Open',     NULL, '9890000004', 1, '9890000004', N'Fastest 50 in District Cup (21 balls)',N'Rajarampuri, Kolhapur',           N'AKSHAY',     45, N'M',   31.5, 40.0, N'photos/skpl_p04.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl'),
    (@LinkId, 5, N'Nashik',      N'Nashik',      N'Pranav Patil',      N'Bowler',        '2000-08-30', N'Open',     NULL, '9890000005', 0, NULL,         N'Right-arm swing bowler',               N'College Road, Nashik',            N'PRANAV',     11, N'M',   31.0, 40.5, N'photos/skpl_p05.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl'),
    (@LinkId, 6, N'Sangli',      N'Sangli',      N'Omkar More',        N'All-Rounder',   '1998-04-12', N'Open',     NULL, '9890000006', 1, '9890000006', N'3x Man of the Match',                  N'Vishrambag, Sangli',              N'OMKAR',      23, N'L',   33.0, 41.0, N'photos/skpl_p06.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl'),
    (@LinkId, 7, N'Pune',        N'Pimpri',      N'Nikhil Kale',       N'Wicket-Keeper', '1997-09-09', N'Open',     NULL, '9890000007', 1, '9890000007', N'Best Keeper 2025',                     N'Nigdi Pradhikaran, Pimpri',       N'NIKHIL',     1,  N'L',   34.0, 40.5, N'photos/skpl_p07.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl'),
    (@LinkId, 8, N'Solapur',     N'Solapur',     N'Aditya Deshpande',  N'Batsman',       '2002-02-26', N'Open',     NULL, '9890000008', 1, '9890000008', N'Powerplay specialist',                 N'Saat Rasta, Solapur',             N'ADITYA',     10, N'M',   32.0, 39.5, N'photos/skpl_p08.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl'),
    (@LinkId, 9, N'Aurangabad',  N'Aurangabad',  N'Siddharth Mane',    N'Bowler',        '1999-06-17', N'Open',     NULL, '9890000009', 0, NULL,         N'Hat-trick in semi-final',              N'CIDCO N-5, Aurangabad',           N'SID',        27, N'L',   33.5, 41.5, N'photos/skpl_p09.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl'),
    (@LinkId,10, N'Ahmednagar',  N'Ahmednagar',  N'Tushar Gaikwad',    N'All-Rounder',   '1994-12-03', N'Open',     NULL, '9890000010', 1, '9890000010', N'Hard-hitting finisher',                N'Savedi, Ahmednagar',              N'TUSHAR',     33, N'XL',  35.0, 41.5, N'photos/skpl_p10.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl'),
    (@LinkId,11, N'Daund',       N'Daund',       N'Prasad Shinde',     N'Batsman',       '2001-05-11', N'Open',     NULL, '9890000011', 1, '9890000011', NULL,                                    N'Main Market, Daund',              N'PRASAD',     12, N'M',   31.0, 40.0, N'photos/skpl_p11.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl'),
    (@LinkId,12, N'Saswad',      N'Purandar',    N'Rohan Bhosale',     N'Bowler',        '1998-10-28', N'Open',     NULL, '9890000012', 1, '9890000012', N'Death overs yorker specialist',        N'Shaniwar Peth, Saswad',           N'ROHAN',      63, N'L',   33.0, 41.0, N'photos/skpl_p12.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl'),
    (@LinkId,13, N'Phaltan',     N'Phaltan',     N'Mayur Chavan',      N'All-Rounder',   '1996-08-04', N'Open',     NULL, '9890000013', 0, NULL,         N'Leg-spin & middle-order bat',          N'Laxminagar, Phaltan',             N'MAYUR',      24, N'L',   34.0, 40.5, N'photos/skpl_p13.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl'),
    (@LinkId,14, N'Latur',       N'Latur',       N'Yash Sawant',       N'Batsman',       '2006-03-15', N'Under-21', NULL, '9890000014', 1, '9890000014', N'U-19 district captain',                N'Ausa Road, Latur',                N'YASH',       8,  N'S',   29.5, 38.5, N'photos/skpl_p14.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl'),
    (@LinkId,15, N'Pune',        N'Haveli',      N'Kiran Phadke',      N'Wicket-Keeper', '1993-07-19', N'Open',     NULL, '9890000015', 1, '9890000015', N'Safe gloves, aggressive opener',       N'Kothrud, Pune',                   N'KIRAN',      17, N'XL',  35.5, 42.0, N'photos/skpl_p15.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl'),
    (@LinkId,16, N'Indapur',     N'Indapur',     N'Swapnil Salunkhe',  N'Bowler',        '1999-11-23', N'Open',     NULL, '9890000016', 1, '9890000016', N'Left-arm fast medium',                 N'Bhigwan Road, Indapur',           N'SWAPNIL',    55, N'M',   32.0, 40.5, N'photos/skpl_p16.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl'),
    (@LinkId,17, N'Shirur',      N'Shirur',      N'Vishal Dhumal',     N'Batsman',       '1989-02-08', N'Veterans', NULL, '9890000017', 0, NULL,         N'2 centuries in tennis-ball cricket',   N'Ghodnadi, Shirur',                N'VISHAL',     9,  N'XXL', 37.0, 42.0, N'photos/skpl_p17.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl'),
    (@LinkId,18, N'Junnar',      N'Junnar',      N'Harshad Joshi',     N'All-Rounder',   '2000-04-27', N'Open',     NULL, '9890000018', 1, '9890000018', NULL,                                    N'Narayangaon, Junnar',             N'HARSHAD',    19, N'M',   32.0, 40.0, N'photos/skpl_p18.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl'),
    (@LinkId,19, N'Karad',       N'Karad',       N'Ganesh Naik',       N'Bowler',        '1995-09-14', N'Open',     NULL, '9890000019', 1, '9890000019', N'Best Economy Award 2026',              N'Shaniwar Peth, Karad',            N'GANESH',     77, N'L',   33.0, 41.0, N'photos/skpl_p19.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl'),
    (@LinkId,20, N'Baramati',    N'Baramati',    N'Amit Pawar',        N'Batsman',       '1998-01-05', N'Open',     NULL, '9890000020', 1, '9890000020', NULL,                                    N'MIDC Colony, Baramati',           N'AMIT',       14, N'L',   33.5, 40.5, N'photos/skpl_p20.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl'),
    (@LinkId,21, N'Pune',        N'Pune',        N'Deepak Mahajan',    N'Wicket-Keeper', '1996-06-21', N'Open',     NULL, '9890000021', 1, '9890000021', N'Fastest stumping in SPL Trial',        N'Wakad, Pune',                     N'DEEPAK',     3,  N'M',   32.0, 40.0, N'photos/skpl_p21.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl'),
    (@LinkId,22, N'Maval',       N'Maval',       N'Sanket Raut',       N'All-Rounder',   '2001-12-10', N'Open',     NULL, '9890000022', 0, NULL,         N'Genuine pace + clean striker',         N'Talegaon Dabhade, Maval',         N'SANKET',     29, N'L',   33.0, 41.0, N'photos/skpl_p22.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl'),
    (@LinkId,23, N'Bhor',        N'Bhor',        N'Piyush Kadam',      N'Batsman',       '2007-07-02', N'Under-21', NULL, '9890000023', 1, '9890000023', N'Promising left-hand opener',           N'Bhor Town, Pune',                 N'PIYUSH',     16, N'S',   30.0, 38.5, N'photos/skpl_p23.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl'),
    (@LinkId,24, N'Jalgaon',     N'Jalgaon',     N'Rahul Sonawane',    N'Bowler',        '1997-03-29', N'Open',     NULL, '9890000024', 1, '9890000024', N'15 wickets in 6 matches',              N'Ring Road, Jalgaon',              N'RAHUL',      51, N'M',   32.0, 40.0, N'photos/skpl_p24.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl'),
    (@LinkId,25, N'Dhule',       N'Dhule',       N'Aniket Borse',      N'Batsman',       '1999-08-18', N'Open',     NULL, '9890000025', 1, '9890000025', NULL,                                    N'Deopur, Dhule',                   N'ANIKET',     4,  N'L',   33.5, 41.0, N'photos/skpl_p25.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl'),
    (@LinkId,26, N'Beed',        N'Beed',        N'Vaibhav Mulik',     N'All-Rounder',   '1995-10-06', N'Open',     NULL, '9890000026', 0, NULL,         N'Off-spin + anchor batter',             N'Subhash Road, Beed',              N'VAIBHAV',    21, N'XL',  35.0, 41.5, N'photos/skpl_p26.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl'),
    (@LinkId,27, N'Nanded',      N'Nanded',      N'Nitin Pathak',      N'Bowler',        '1998-05-03', N'Open',     NULL, '9890000027', 1, '9890000027', NULL,                                    N'Taroda Naka, Nanded',             N'NITIN',      66, N'M',   32.0, 40.0, N'photos/skpl_p27.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl'),
    (@LinkId,28, N'Pune',        N'Hadapsar',    N'Sameer Kamble',     N'Batsman',       '2000-09-25', N'Open',     NULL, '9890000028', 1, '9890000028', N'4 sixes in an over (Final 2026)',      N'Magarpatta Road, Hadapsar',       N'SAMEER',     22, N'M',   31.5, 39.5, N'photos/skpl_p28.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl'),
    (@LinkId,29, N'Ambegaon',    N'Ambegaon',    N'Kunal Ghorpade',    N'All-Rounder',   '1996-11-12', N'Open',     NULL, '9890000029', 1, '9890000029', N'Athletic boundary fielder',            N'Manchar, Pune',                   N'KUNAL',      31, N'L',   33.0, 41.0, N'photos/skpl_p29.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl'),
    (@LinkId,30, N'Mulshi',      N'Mulshi',      N'Tejas Jagtap',      N'Bowler',        '2005-04-08', N'Under-21', NULL, '9890000030', 1, '9890000030', NULL,                                    N'Pirangut, Mulshi',                N'TEJAS',      88, N'S',   30.0, 39.0, N'photos/skpl_p30.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl'),
    (@LinkId,31, N'Satara',      N'Wai',         N'Pratik Dixit',      N'Wicket-Keeper', '1999-02-14', N'Open',     NULL, '9890000031', 0, NULL,         NULL,                                    N'Dhom Road, Wai',                  N'PRATIK',     5,  N'L',   33.5, 40.5, N'photos/skpl_p31.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl'),
    (@LinkId,32, N'Ichalkaranji',N'Hatkanangle', N'Rajesh Mohite',     N'Batsman',       '1988-06-30', N'Veterans', NULL, '9890000032', 1, '9890000032', N'Experienced middle-order bat',         N'Station Road, Ichalkaranji',      N'RAJESH',     15, N'XL',  36.0, 41.5, N'photos/skpl_p32.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl'),
    (@LinkId,33, N'Pune',        N'Haveli',      N'Abhishek Gokhale',  N'Bowler',        '2001-01-22', N'Open',     NULL, '9890000033', 1, '9890000033', N'Mystery spin bowler',                  N'Baner, Pune',                     N'ABHISHEK',   44, N'M',   31.0, 40.0, N'photos/skpl_p33.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl'),
    (@LinkId,34, N'Parbhani',    N'Parbhani',    N'Suraj Choudhary',   N'All-Rounder',   '1997-08-09', N'Open',     NULL, '9890000034', 1, '9890000034', NULL,                                    N'Vasmat Road, Parbhani',           N'SURAJ',      36, N'L',   34.0, 41.0, N'photos/skpl_p34.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl'),
    (@LinkId,35, N'Osmanabad',   N'Osmanabad',   N'Yogesh Phadtare',   N'Batsman',       '1994-12-17', N'Open',     NULL, '9890000035', 0, NULL,         NULL,                                    N'Tambri Vibhag, Osmanabad',        N'YOGESH',     20, N'L',   34.0, 40.5, N'photos/skpl_p35.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl'),
    (@LinkId,36, N'Ratnagiri',   N'Ratnagiri',   N'Nilesh Bhoite',     N'Bowler',        '1998-03-07', N'Open',     NULL, '9890000036', 1, '9890000036', N'5/18 in Konkan League',                N'Maruti Mandir, Ratnagiri',        N'NILESH',     71, N'M',   32.0, 40.0, N'photos/skpl_p36.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl'),
    (@LinkId,37, N'Chiplun',     N'Chiplun',     N'Hemant Shirke',     N'Batsman',       '1996-10-19', N'Open',     NULL, '9890000037', 1, '9890000037', NULL,                                    N'Bahadur Shaikh Naka, Chiplun',    N'HEMANT',     2,  N'M',   32.0, 39.5, N'photos/skpl_p37.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl'),
    (@LinkId,38, N'Jejuri',      N'Purandar',    N'Mahesh Khade',      N'All-Rounder',   '2000-05-24', N'Open',     NULL, '9890000038', 1, '9890000038', N'Consistent 30+ avg all-rounder',       N'Khandoba Road, Jejuri',           N'MAHESH',     38, N'L',   33.0, 41.0, N'photos/skpl_p38.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl'),
    (@LinkId,39, N'Alibag',      N'Alibag',      N'Dinesh Patwardhan', N'Bowler',        '1995-07-11', N'Open',     NULL, '9890000039', 0, NULL,         NULL,                                    N'Chendhare, Alibag',               N'DINESH',     91, N'XL',  35.0, 42.0, N'photos/skpl_p39.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl'),
    (@LinkId,40, N'Panvel',      N'Panvel',      N'Arjun Magar',       N'Batsman',       '2002-11-28', N'Open',     NULL, '9890000040', 1, '9890000040', N'Clean hitter down the ground',         N'New Panvel East',                 N'ARJUN',      6,  N'M',   31.5, 40.0, N'photos/skpl_p40.jpg', NULL, 1, @NowUtc, 'APPROVED', @AdminId, @NowUtc, 0, @NowUtc, 'seed-skpl');

-- Grab captain Registration IDs (REG-0001, REG-0002, REG-0003)
DECLARE @Cap1RegId BIGINT = (SELECT [registration_id] FROM [Registrations] WHERE [link_id] = @LinkId AND [reg_number] = 1);
DECLARE @Cap2RegId BIGINT = (SELECT [registration_id] FROM [Registrations] WHERE [link_id] = @LinkId AND [reg_number] = 2);
DECLARE @Cap3RegId BIGINT = (SELECT [registration_id] FROM [Registrations] WHERE [link_id] = @LinkId AND [reg_number] = 3);

-- 4. Create Auction (LIVE!)
INSERT INTO [Auctions]
    ([tournament_id], [title], [starting_points], [base_bid], [status], [current_lot_id], [created_by], [created_at_utc], [updated_at_utc])
VALUES
    (@TournamentId, N'SK Premier League 2027 — Live Auction', 1000, 10, 'LIVE', NULL, @AdminId, @NowUtc, @NowUtc);
DECLARE @AuctionId INT = SCOPE_IDENTITY();

-- 5. Create 3 Teams with Captains from existing Approved players (full 1000 pts purse preserved)
INSERT INTO [AuctionTeams] ([auction_id], [team_name], [captain_name], [captain_registration_id], [color_hex], [starting_points], [remaining_points], [created_at_utc])
VALUES (@AuctionId, N'Royal Strikers', N'Rohit Deshmukh', @Cap1RegId, '#2563eb', 1000, 1000, @NowUtc);
DECLARE @Team1Id INT = SCOPE_IDENTITY();

INSERT INTO [AuctionTeams] ([auction_id], [team_name], [captain_name], [captain_registration_id], [color_hex], [starting_points], [remaining_points], [created_at_utc])
VALUES (@AuctionId, N'Deccan Warriors', N'Vikram Pawar', @Cap2RegId, '#dc2626', 1000, 1000, @NowUtc);
DECLARE @Team2Id INT = SCOPE_IDENTITY();

INSERT INTO [AuctionTeams] ([auction_id], [team_name], [captain_name], [captain_registration_id], [color_hex], [starting_points], [remaining_points], [created_at_utc])
VALUES (@AuctionId, N'Sahyadri Kings', N'Sagar Jadhav', @Cap3RegId, '#d97706', 1000, 1000, @NowUtc);
DECLARE @Team3Id INT = SCOPE_IDENTITY();

-- 6. Populate AuctionLots:
--    3 Captains -> SOLD with sold_price = 0 and sale_order = NULL (removed from bowl & safe from Undo Last Sale)
--    Remaining 37 players -> IN_BOWL ready for live chit draw!
INSERT INTO [AuctionLots] ([auction_id], [registration_id], [status], [sold_to_team_id], [sold_price], [sold_at_utc], [round_number], [sale_order])
SELECT
    @AuctionId,
    r.[registration_id],
    CASE
        WHEN r.[registration_id] IN (@Cap1RegId, @Cap2RegId, @Cap3RegId) THEN 'SOLD'
        ELSE 'IN_BOWL'
    END,
    CASE r.[registration_id]
        WHEN @Cap1RegId THEN @Team1Id
        WHEN @Cap2RegId THEN @Team2Id
        WHEN @Cap3RegId THEN @Team3Id
        ELSE NULL
    END,
    CASE
        WHEN r.[registration_id] IN (@Cap1RegId, @Cap2RegId, @Cap3RegId) THEN 0
        ELSE NULL
    END,
    CASE
        WHEN r.[registration_id] IN (@Cap1RegId, @Cap2RegId, @Cap3RegId) THEN @NowUtc
        ELSE NULL
    END,
    1,
    NULL
FROM [Registrations] r
WHERE r.[link_id] = @LinkId
ORDER BY r.[reg_number];

COMMIT TRANSACTION;

SELECT a.[auction_id], t.[tournament_id], t.[name] AS tournament_name, a.[status],
       (SELECT COUNT(*) FROM [Registrations] r WHERE r.[link_id] = @LinkId AND r.[is_deleted] = 0) AS total_players,
       (SELECT COUNT(*) FROM [AuctionTeams] tm WHERE tm.[auction_id] = @AuctionId) AS total_teams,
       (SELECT COUNT(*) FROM [AuctionLots] lt WHERE lt.[auction_id] = @AuctionId AND lt.[status] = 'IN_BOWL') AS in_bowl,
       (SELECT COUNT(*) FROM [AuctionLots] lt WHERE lt.[auction_id] = @AuctionId AND lt.[status] = 'SOLD' AND lt.[sale_order] IS NULL) AS assigned_captains
FROM [Auctions] a
JOIN [Tournaments] t ON t.[tournament_id] = a.[tournament_id]
WHERE a.[auction_id] = @AuctionId;

PRINT 'SK Premier League 2027 live auction test data created!';
