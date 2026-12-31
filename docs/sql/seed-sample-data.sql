-- RegLink Sample Seed Data (SAFE FOR LOCAL DEV / EXPORT TESTING ONLY)
-- Creates 2 tournaments, 2 registration links (Edition 1 and Edition 2),
-- and 20 fake player registrations with Marathi/Devanagari + English names,
-- mixed statuses, and intentional duplicate jersey numbers (#7, #18).
-- Prerequisites: schema-idempotent.sql applied AND at least 1 AdminUser exists.

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET NOCOUNT ON;

DECLARE @AdminId INT = (SELECT TOP 1 [admin_id] FROM [AdminUsers] ORDER BY [admin_id]);
IF @AdminId IS NULL
BEGIN
    RAISERROR('No AdminUsers found. Run the app once with SeedAdmin configured first.', 16, 1);
    RETURN;
END;

DECLARE @NowUtc DATETIME2(0) = SYSUTCDATETIME();
DECLARE @ExpiresUtc DATETIME2(0) = DATEADD(DAY, 14, @NowUtc);

-- Tournament 1 (Edition 1 -> played_before must be NULL)
IF NOT EXISTS (SELECT 1 FROM [RegistrationLinks] WHERE [slug] = 'DEMO1PL202')
BEGIN
    INSERT INTO [Tournaments] ([name], [edition_number], [venue], [start_date], [end_date], [created_at_utc])
    VALUES (N'Sahyadri Cricket Cup 2027', 1, N'Shivaji Maidan, Baramati', '2027-02-10', '2027-02-14', @NowUtc);
    DECLARE @T1 INT = SCOPE_IDENTITY();

    INSERT INTO [RegistrationLinks]
        ([tournament_id], [slug], [title], [details], [expires_at_utc], [is_open], [max_registrations],
         [age_categories_json], [age_on_date], [tshirt_sizes_json], [id_doc_mode], [id_doc_label],
         [next_reg_number], [is_archived], [created_by], [created_at_utc], [updated_at_utc])
    VALUES
        (@T1, 'DEMO1PL202', N'Sahyadri Cup - Open Group Registration',
         N'Entry Fee: Rs. 500 per player' + CHAR(10) + N'Prize: Trophy + Rs. 51,000 Cash' + CHAR(10) + N'Contact: Organiser Committee',
         @ExpiresUtc, 1, 150,
         N'[{"name":"Under-19","minAge":8,"maxAge":19},{"name":"Open","minAge":20,"maxAge":39},{"name":"Veterans","minAge":40,"maxAge":80}]',
         '2027-02-10', N'["XS","S","M","L","XL","XXL","3XL"]', 'OPTIONAL', N'Aadhaar card',
         11, 0, @AdminId, @NowUtc, @NowUtc);
    DECLARE @L1 INT = SCOPE_IDENTITY();

    INSERT INTO [Registrations]
        ([link_id],[reg_number],[belongs_from],[taluka],[full_name],[player_role],[date_of_birth],[age_category],[played_before],
         [contact_no],[has_cricheroes],[cricheroes_mobile],[achievements],[address],[tshirt_name],[tshirt_number],[tshirt_size],
         [lower_waist_size],[lower_height],[photo_path],[id_doc_path],[consent_given],[consent_at_utc],[status],[is_deleted],[submitted_at_utc],[ip_hash])
    VALUES
        (@L1,1,N'बारामती',N'बारामती',N'रोहित पाटील',N'Batsman','1998-05-12',N'Open',NULL,'9822000001',1,'9822000001',N'Best Batsman 2025',N'गांधी चौक, बारामती, पुणे',N'ROHIT',7,N'M',32.0,40.0,N'photos/sample1.jpg',NULL,1,@NowUtc,'APPROVED',0,@NowUtc,'seed-hash'),
        (@L1,2,N'इंदापूर',N'इंदापूर',N'सचिन देशमुख',N'All-Rounder','1995-08-21',N'Open',NULL,'9822000002',1,'9822000002',N'3x Man of the Match',N'स्टेशन रोड, इंदापूर',N'SACHIN',7,N'L',34.0,41.0,N'photos/sample2.jpg',NULL,1,@NowUtc,'APPROVED',0,@NowUtc,'seed-hash'),
        (@L1,3,N'Daund',N'Daund',N'Omkar Pawar',N'Bowler','2009-03-04',N'Under-19',NULL,'9822000003',0,NULL,N'U-19 district bowler',N'Near Bus Stand, Daund',N'OMKAR',18,N'S',29.0,38.0,N'photos/sample3.jpg',NULL,1,@NowUtc,'PENDING',0,@NowUtc,'seed-hash'),
        (@L1,4,N'Phaltan',N'Phaltan',N'Siddharth Jadhav',N'Wicket-Keeper','1997-11-18',N'Open',NULL,'9822000004',1,'9822000004',NULL,N'Laxminagar, Phaltan',N'SIDDHARTH',18,N'XL',36.0,42.0,N'photos/sample4.jpg',NULL,1,@NowUtc,'PENDING',0,@NowUtc,'seed-hash'),
        (@L1,5,N'सुपे',N'बारामती',N'विशाल कुलकर्णी',N'Batsman','1982-01-15',N'Veterans',NULL,'9822000005',0,NULL,N'Captain, Supe XI',N'मुख्य पेठ, सुपे, बारामती',N'VISHAL',10,N'L',35.0,40.5,N'photos/sample5.jpg',NULL,1,@NowUtc,'APPROVED',0,@NowUtc,'seed-hash'),
        (@L1,6,N'Saswad',N'Purandar',N'Prasad Bhosale',N'All-Rounder','1999-07-09',N'Open',NULL,'9822000006',1,'9822000006',N'50* in final 2026',N'Shaniwar Peth, Saswad',N'PRASAD',45,N'M',32.5,39.5,N'photos/sample6.jpg',NULL,1,@NowUtc,'PENDING',0,@NowUtc,'seed-hash'),
        (@L1,7,N'जेजुरी',N'पुरंदर',N'अजिंक्य मोरे',N'Bowler','2000-02-28',N'Open',NULL,'9822000007',0,NULL,NULL,N'खंडोबा रोड, जेजुरी',N'AJINKYA',99,N'L',33.0,41.0,N'photos/sample7.jpg',NULL,1,@NowUtc,'REJECTED',0,@NowUtc,'seed-hash'),
        (@L1,8,N'Baramati',N'Baramati',N'Nikhil Shinde',N'Batsman','2002-09-30',N'Open',NULL,'9822000008',1,'9822000008',NULL,N'MIDC Road, Baramati',N'NIKHIL',12,N'M',31.0,40.0,N'photos/sample8.jpg',NULL,1,@NowUtc,'APPROVED',0,@NowUtc,'seed-hash'),
        (@L1,9,N'Nira',N'Purandar',N'Tushar Gaikwad',N'Wicket-Keeper','1996-04-22',N'Open',NULL,'9822000009',0,NULL,N'Fastest stumping record',N'Market Yard, Nira',N'TUSHAR',1,N'XL',36.0,41.5,N'photos/sample9.jpg',NULL,1,@NowUtc,'PENDING',0,@NowUtc,'seed-hash'),
        (@L1,10,N'सोमेश्वरनगर',N'बारामती',N'गणेश जगताप',N'Bowler','1994-12-03',N'Open',NULL,'9822000010',1,'9822000010',N'Hat-trick 2026',N'सोमेश्वरनगर, पुणे',N'GANESH',23,N'XXL',38.0,42.5,N'photos/sample10.jpg',NULL,1,@NowUtc,'APPROVED',0,@NowUtc,'seed-hash');
END;

-- Tournament 2 (Edition 2 -> played_before populated)
IF NOT EXISTS (SELECT 1 FROM [RegistrationLinks] WHERE [slug] = 'DEMO2PL202')
BEGIN
    INSERT INTO [Tournaments] ([name], [edition_number], [venue], [start_date], [end_date], [created_at_utc])
    VALUES (N'पुणे ग्रामीण चषक (Edition 2)', 2, N'Nehru Stadium Ground, Pune', '2027-03-01', '2027-03-05', @NowUtc);
    DECLARE @T2 INT = SCOPE_IDENTITY();

    INSERT INTO [RegistrationLinks]
        ([tournament_id], [slug], [title], [details], [expires_at_utc], [is_open], [max_registrations],
         [age_categories_json], [age_on_date], [tshirt_sizes_json], [id_doc_mode], [id_doc_label],
         [next_reg_number], [is_archived], [created_by], [created_at_utc], [updated_at_utc])
    VALUES
        (@T2, 'DEMO2PL202', N'सीझन २ - खेळाडू नोंदणी',
         N'प्रवेश फी: रु. 400' + CHAR(10) + N'सर्व खेळाडूंसाठी टी-शर्ट व लोअर मोफत',
         @ExpiresUtc, 1, 100,
         N'[{"name":"Open","minAge":15,"maxAge":45}]',
         '2027-03-01', N'["S","M","L","XL","XXL"]', 'REQUIRED', N'Aadhaar card',
         11, 0, @AdminId, @NowUtc, @NowUtc);
    DECLARE @L2 INT = SCOPE_IDENTITY();

    INSERT INTO [Registrations]
        ([link_id],[reg_number],[belongs_from],[taluka],[full_name],[player_role],[date_of_birth],[age_category],[played_before],
         [contact_no],[has_cricheroes],[cricheroes_mobile],[achievements],[address],[tshirt_name],[tshirt_number],[tshirt_size],
         [lower_waist_size],[lower_height],[photo_path],[id_doc_path],[consent_given],[consent_at_utc],[status],[is_deleted],[submitted_at_utc],[ip_hash])
    VALUES
        (@L2,1,N'शिरूर',N'शिरूर',N'अक्षय काळे',N'All-Rounder','1997-06-14',N'Open',1,'9833000001',1,'9833000001',N'Played Season 1',N'मुख्य रोड, शिरूर',N'AKSHAY',11,N'M',32.0,40.0,N'photos/sample11.jpg',NULL,1,@NowUtc,'APPROVED',0,@NowUtc,'seed-hash'),
        (@L2,2,N'Khed',N'Khed',N'Mahesh Kadam',N'Batsman','1999-02-11',N'Open',0,'9833000002',0,NULL,NULL,N'Rajgurunagar, Khed',N'MAHESH',24,N'L',34.0,41.0,N'photos/sample12.jpg',NULL,1,@NowUtc,'PENDING',0,@NowUtc,'seed-hash'),
        (@L2,3,N'Maval',N'Maval',N'Tejas Kulkarni',N'Bowler','2001-10-08',N'Open',1,'9833000003',1,'9833000003',NULL,N'Talegaon Dabhade',N'TEJAS',11,N'M',31.0,39.0,N'photos/sample13.jpg',NULL,1,@NowUtc,'PENDING',0,@NowUtc,'seed-hash'),
        (@L2,4,N'हवेली',N'हवेली',N'सौरभ सावंत',N'Wicket-Keeper','1996-08-25',N'Open',1,'9833000004',1,'9833000004',N'Best Keeper S1',N'वाघोली, पुणे',N'SAURABH',33,N'XL',36.0,42.0,N'photos/sample14.jpg',NULL,1,@NowUtc,'APPROVED',0,@NowUtc,'seed-hash'),
        (@L2,5,N'Junnar',N'Junnar',N'Kiran Dhumal',N'Batsman','1993-03-19',N'Open',0,'9833000005',0,NULL,NULL,N'Narayangaon, Junnar',N'KIRAN',5,N'L',34.0,41.0,N'photos/sample15.jpg',NULL,1,@NowUtc,'APPROVED',0,@NowUtc,'seed-hash'),
        (@L2,6,N'आंबेगाव',N'आंबेगाव',N'प्रवीण चव्हाण',N'All-Rounder','1998-11-02',N'Open',1,'9833000006',1,'9833000006',NULL,N'मंचर, पुणे',N'PRAVIN',27,N'M',32.0,40.0,N'photos/sample16.jpg',NULL,1,@NowUtc,'PENDING',0,@NowUtc,'seed-hash'),
        (@L2,7,N'Mulshi',N'Mulshi',N'Swapnil Raut',N'Bowler','2000-07-07',N'Open',0,'9833000007',0,NULL,NULL,N'Pirangut, Mulshi',N'SWAPNIL',9,N'S',30.0,38.5,N'photos/sample17.jpg',NULL,1,@NowUtc,'PENDING',0,@NowUtc,'seed-hash'),
        (@L2,8,N'भोर',N'भोर',N'मयूर गायकवाड',N'Batsman','1995-04-04',N'Open',1,'9833000008',1,'9833000008',NULL,N'भोर शहर, पुणे',N'MAYUR',17,N'XL',35.5,41.5,N'photos/sample18.jpg',NULL,1,@NowUtc,'APPROVED',0,@NowUtc,'seed-hash'),
        (@L2,9,N'Velhe',N'Velhe',N'Rohan Mane',N'All-Rounder','1999-12-21',N'Open',0,'9833000009',0,NULL,NULL,N'Velhe Budruk',N'ROHAN',21,N'L',33.0,40.5,N'photos/sample19.jpg',NULL,1,@NowUtc,'PENDING',0,@NowUtc,'seed-hash'),
        (@L2,10,N'दौंड',N'दौंड',N'अमित भोसले',N'Bowler','1992-01-30',N'Open',1,'9833000010',1,'9833000010',N'Best Economy',N'पाटस, दौंड',N'AMIT',99,N'XXL',38.0,42.5,N'photos/sample20.jpg',NULL,1,@NowUtc,'APPROVED',0,@NowUtc,'seed-hash');
END;

PRINT 'Sample seed complete.';
