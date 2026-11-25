/* LOCAL DEV ONLY. Mirrors the two sample claims in the UI mock.
   Runs only when the database has no contractors yet, so it never touches real data.
   AuthIds are placeholders: when you sign in through Auth0, AppUserUpsert creates
   your real user. To act as a sample user, put your Auth0 sub in its AuthId.
   File rows point at blobs that do not exist in Azurite. */
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF EXISTS (SELECT 1 FROM dbo.Contractor)
BEGIN
    PRINT 'Sample data skipped: Contractor table is not empty.';
    RETURN;
END

BEGIN TRAN;

DECLARE @Co INT, @CUser INT, @Rev1 INT, @Rev2 INT, @C1 INT, @C2 INT;

INSERT dbo.Contractor (Name, Email, Phone) VALUES (N'Sample Roofing Co', N'office@example.com', '555-0100');
SET @Co = SCOPE_IDENTITY();
INSERT dbo.Contractor (Name, Email) VALUES (N'Second Sample Roofing', N'info@example.org');

INSERT dbo.AppUser (AuthId, Email, DisplayName, Role, ContractorId)
VALUES ('auth0|sample-contractor-1', N'contractor1@example.com', N'Sample Contractor', 'Contractor', @Co);
SET @CUser = SCOPE_IDENTITY();

INSERT dbo.AppUser (AuthId, Email, DisplayName, Role)
VALUES ('auth0|sample-reviewer-1', N'reviewer1@example.com', N'Sample Reviewer', 'Reviewer');
SET @Rev1 = SCOPE_IDENTITY();

INSERT dbo.AppUser (AuthId, Email, DisplayName, Role)
VALUES ('auth0|sample-admin-1', N'admin1@example.com', N'Sample Admin', 'Admin');
SET @Rev2 = SCOPE_IDENTITY();

-- Claim 1: Submitted ("New"), 6 photos
INSERT dbo.Claim (ContractorId, SubmittedByUserId, HomeownerName, ClaimNumber, StatusId, SubmittedAt)
VALUES (@Co, @CUser, N'Homeowner A', N'Sample claim 1', 2, DATEADD(HOUR, -3, SYSUTCDATETIME()));
SET @C1 = SCOPE_IDENTITY();

-- Claim 2: InReview, 9 photos, one finding
INSERT dbo.Claim (ContractorId, SubmittedByUserId, HomeownerName, ClaimNumber, StatusId, AssignedToUserId, SubmittedAt)
VALUES (@Co, @CUser, N'Homeowner B', N'Sample claim 2', 3, @Rev1, DATEADD(DAY, -1, SYSUTCDATETIME()));
SET @C2 = SCOPE_IDENTITY();

;WITH n AS (SELECT TOP (9) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS i FROM sys.all_objects)
INSERT dbo.ClaimFile (ClaimId, FileTypeId, OriginalFileName, BlobContainer, BlobName, ContentType, SizeBytes, IsUploaded, UploadedAt, UploadedByUserId)
SELECT c.ClaimId, x.FileTypeId, x.FileName, 'claim-files',
       CONCAT('claims/', c.ClaimId, '/', x.FileName), x.ContentType, 250000, 1, c.SubmittedAt, @CUser
FROM (VALUES (@C1, 6), (@C2, 9)) AS c0 (ClaimId, Photos)
JOIN dbo.Claim c ON c.ClaimId = c0.ClaimId
CROSS APPLY (
    SELECT 1, N'Eagle report.pdf', 'application/pdf' UNION ALL
    SELECT 2, N'Estimate.pdf',     'application/pdf' UNION ALL
    SELECT 3, CONCAT(N'photo-', n.i, N'.jpg'), 'image/jpeg' FROM n WHERE n.i <= c0.Photos
) AS x (FileTypeId, FileName, ContentType);

INSERT dbo.Finding (ClaimId, Description, Amount, ItemType, Priority, CreatedByUserId)
VALUES (@C2, N'Ridge cap replacement missing from estimate', 640.00, 'missing', 1, @Rev1);

INSERT dbo.ClaimEvent (ClaimId, EventType, FromStatusId, ToStatusId, IsInternal, ActorUserId, CreatedAt)
SELECT ClaimId, 'Created',   NULL, 1, 0, @CUser, DATEADD(MINUTE, -10, SubmittedAt) FROM dbo.Claim WHERE ClaimId IN (@C1, @C2)
UNION ALL
SELECT ClaimId, 'Submitted', 1,    2, 0, @CUser, SubmittedAt FROM dbo.Claim WHERE ClaimId IN (@C1, @C2)
UNION ALL
SELECT ClaimId, 'TeamNotified', NULL, NULL, 1, NULL, SubmittedAt FROM dbo.Claim WHERE ClaimId IN (@C1, @C2)
UNION ALL
SELECT @C2, 'Assigned', 2, 3, 1, @Rev1, DATEADD(HOUR, 2, SubmittedAt) FROM dbo.Claim WHERE ClaimId = @C2
UNION ALL
SELECT @C2, 'StatusChanged', 2, 3, 0, @Rev1, DATEADD(HOUR, 2, SubmittedAt) FROM dbo.Claim WHERE ClaimId = @C2;

COMMIT;
PRINT 'Sample data inserted.';
GO

/* Account managers for the sample companies. A separate batch so it also runs on
   databases seeded before Contractor.AccountManagerUserId existed (the batch above
   stops early once contractors exist). Only fills in NULLs on the sample rows:
   the sample reviewer manages Sample Roofing Co; Second Sample Roofing stays
   unassigned, so only the sample admin sees it. */
UPDATE k
SET AccountManagerUserId = u.UserId
FROM dbo.Contractor k
JOIN dbo.AppUser u ON u.AuthId = 'auth0|sample-reviewer-1'
WHERE k.Name = N'Sample Roofing Co' AND k.AccountManagerUserId IS NULL;
GO
