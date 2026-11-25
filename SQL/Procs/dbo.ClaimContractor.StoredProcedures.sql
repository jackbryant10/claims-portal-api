SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* ============================================================
   Contractor-side claim procs. @ContractorId always comes from the
   <namespace>/contractorId claim, never from the request.
   Return codes: 0 OK, 1 NotFound, 2 InvalidState, 3 ValidationFailed
   ============================================================ */

/* Step 1 of "New claim": creates a Draft so files can be uploaded against it. */
CREATE OR ALTER PROCEDURE dbo.ClaimCreate
    @ContractorId     INT,
    @UserId           INT,
    @HomeownerName    NVARCHAR(200),
    @ClaimNumber      NVARCHAR(50),
    @InsuranceCarrier NVARCHAR(150) = NULL,
    @PropertyAddress  NVARCHAR(300) = NULL,
    @ClaimId          INT = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    SET @HomeownerName = LTRIM(RTRIM(@HomeownerName));
    SET @ClaimNumber   = LTRIM(RTRIM(@ClaimNumber));
    IF LEN(@HomeownerName) = 0 OR LEN(@ClaimNumber) = 0 RETURN 3;

    BEGIN TRAN;

    INSERT dbo.Claim (ContractorId, SubmittedByUserId, HomeownerName, ClaimNumber, InsuranceCarrier, PropertyAddress)
    VALUES (@ContractorId, @UserId, @HomeownerName, @ClaimNumber, @InsuranceCarrier, @PropertyAddress);
    SET @ClaimId = SCOPE_IDENTITY();

    INSERT dbo.ClaimEvent (ClaimId, EventType, ToStatusId, ActorUserId)
    VALUES (@ClaimId, 'Created', 1, @UserId);

    COMMIT;
    RETURN 0;
END
GO

/* Edit the claim header while it is still the contractor's to change. */
CREATE OR ALTER PROCEDURE dbo.ClaimUpdateDetails
    @ClaimId          INT,
    @ContractorId     INT,
    @HomeownerName    NVARCHAR(200),
    @ClaimNumber      NVARCHAR(50),
    @InsuranceCarrier NVARCHAR(150) = NULL,
    @PropertyAddress  NVARCHAR(300) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    SET @HomeownerName = LTRIM(RTRIM(@HomeownerName));
    SET @ClaimNumber   = LTRIM(RTRIM(@ClaimNumber));
    IF LEN(@HomeownerName) = 0 OR LEN(@ClaimNumber) = 0 RETURN 3;

    UPDATE dbo.Claim
    SET HomeownerName = @HomeownerName, ClaimNumber = @ClaimNumber,
        InsuranceCarrier = @InsuranceCarrier, PropertyAddress = @PropertyAddress,
        LastUpdatedAt = SYSUTCDATETIME()
    WHERE ClaimId = @ClaimId AND ContractorId = @ContractorId AND IsDeleted = 0
      AND StatusId IN (1, 4);

    IF @@ROWCOUNT = 1 RETURN 0;
    IF EXISTS (SELECT 1 FROM dbo.Claim WHERE ClaimId = @ClaimId AND ContractorId = @ContractorId AND IsDeleted = 0) RETURN 2;
    RETURN 1;
END
GO

/* Draft -> Submitted. Requires an uploaded Eagle report, estimate and at least
   one photo, matching the mock's Submit button rule. The API sends the team
   email after this returns 0 and logs it with ClaimEventCreate('TeamNotified'). */
CREATE OR ALTER PROCEDURE dbo.ClaimSubmit
    @ClaimId      INT,
    @ContractorId INT,
    @UserId       INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @StatusId TINYINT;

    BEGIN TRAN;

    SELECT @StatusId = StatusId
    FROM dbo.Claim WITH (UPDLOCK, HOLDLOCK)
    WHERE ClaimId = @ClaimId AND ContractorId = @ContractorId AND IsDeleted = 0;

    IF @StatusId IS NULL BEGIN ROLLBACK; RETURN 1; END
    IF @StatusId <> 1    BEGIN ROLLBACK; RETURN 2; END

    IF NOT EXISTS (SELECT 1 FROM dbo.ClaimFile WHERE ClaimId = @ClaimId AND FileTypeId = 1 AND IsUploaded = 1 AND IsDeleted = 0)
    OR NOT EXISTS (SELECT 1 FROM dbo.ClaimFile WHERE ClaimId = @ClaimId AND FileTypeId = 2 AND IsUploaded = 1 AND IsDeleted = 0)
    OR NOT EXISTS (SELECT 1 FROM dbo.ClaimFile WHERE ClaimId = @ClaimId AND FileTypeId = 3 AND IsUploaded = 1 AND IsDeleted = 0)
    BEGIN ROLLBACK; RETURN 3; END

    UPDATE dbo.Claim
    SET StatusId = 2, SubmittedAt = SYSUTCDATETIME(), LastUpdatedAt = SYSUTCDATETIME()
    WHERE ClaimId = @ClaimId;

    INSERT dbo.ClaimEvent (ClaimId, EventType, FromStatusId, ToStatusId, ActorUserId)
    VALUES (@ClaimId, 'Submitted', 1, 2, @UserId);

    COMMIT;
    RETURN 0;
END
GO

/* InfoRequested -> InReview: the contractor answers the team's question
   (and has usually uploaded more files first). */
CREATE OR ALTER PROCEDURE dbo.ClaimProvideInfo
    @ClaimId      INT,
    @ContractorId INT,
    @UserId       INT,
    @Message      NVARCHAR(2000) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @StatusId TINYINT;

    BEGIN TRAN;

    SELECT @StatusId = StatusId
    FROM dbo.Claim WITH (UPDLOCK, HOLDLOCK)
    WHERE ClaimId = @ClaimId AND ContractorId = @ContractorId AND IsDeleted = 0;

    IF @StatusId IS NULL BEGIN ROLLBACK; RETURN 1; END
    IF @StatusId <> 4    BEGIN ROLLBACK; RETURN 2; END

    UPDATE dbo.Claim SET StatusId = 3, LastUpdatedAt = SYSUTCDATETIME() WHERE ClaimId = @ClaimId;

    INSERT dbo.ClaimEvent (ClaimId, EventType, FromStatusId, ToStatusId, Message, ActorUserId)
    VALUES (@ClaimId, 'InfoProvided', 4, 3, NULLIF(LTRIM(RTRIM(@Message)), ''), @UserId);

    COMMIT;
    RETURN 0;
END
GO

/* Only an unsubmitted draft can be deleted. */
CREATE OR ALTER PROCEDURE dbo.ClaimDeleteDraft
    @ClaimId      INT,
    @ContractorId INT
AS
BEGIN
    SET NOCOUNT ON;

    UPDATE dbo.Claim
    SET IsDeleted = 1, LastUpdatedAt = SYSUTCDATETIME()
    WHERE ClaimId = @ClaimId AND ContractorId = @ContractorId AND IsDeleted = 0 AND StatusId = 1;

    IF @@ROWCOUNT = 1 RETURN 0;
    IF EXISTS (SELECT 1 FROM dbo.Claim WHERE ClaimId = @ClaimId AND ContractorId = @ContractorId AND IsDeleted = 0) RETURN 2;
    RETURN 1;
END
GO

/* Contractor sidebar ("My claims"). The savings total is only exposed once
   findings have been sent. */
CREATE OR ALTER PROCEDURE dbo.ClaimGetListForContractor
    @ContractorId INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT c.ClaimId, c.HomeownerName, c.ClaimNumber, c.InsuranceCarrier,
           c.StatusId, s.Code AS StatusCode, s.Name AS StatusName,
           c.CreatedAt, c.SubmittedAt, c.FindingsSentAt, c.LastUpdatedAt,
           u.DisplayName AS SubmittedByName,
           CASE WHEN c.StatusId = 5 THEN f.Total END AS TotalSavings
    FROM dbo.Claim c
    JOIN dbo.ClaimStatus s ON s.StatusId = c.StatusId
    JOIN dbo.AppUser u     ON u.UserId = c.SubmittedByUserId
    OUTER APPLY (SELECT SUM(Amount) AS Total FROM dbo.Finding WHERE ClaimId = c.ClaimId AND IsDeleted = 0) f
    WHERE c.ContractorId = @ContractorId AND c.IsDeleted = 0
    ORDER BY c.CreatedAt DESC;
END
GO
