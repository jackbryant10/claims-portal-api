SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* ============================================================
   Procs used by both views. @ContractorId = NULL means a team user.
   @TeamScopeUserId (no default): a Reviewer's UserId limits the team view
   to the companies they manage; NULL for admins and contractors.
   ============================================================ */

/*
 Claim detail. Returns 1 with NO result sets when the claim does not exist or
 is not visible to the caller. Otherwise five result sets, in this order:
   1. header (one row)
   2. files (uploaded, not deleted)
   3. findings - team: always; contractor: only once StatusId = 5
   4. events   - contractor: IsInternal = 0 only
   5. links    (not deleted)
*/
CREATE OR ALTER PROCEDURE dbo.ClaimGetById
    @ClaimId         INT,
    @ContractorId    INT = NULL,
    @TeamScopeUserId INT
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @StatusId TINYINT;

    SELECT @StatusId = StatusId
    FROM dbo.Claim
    WHERE ClaimId = @ClaimId AND IsDeleted = 0
      AND (@ContractorId IS NULL OR ContractorId = @ContractorId)
      AND (@ContractorId IS NOT NULL OR StatusId > 1)
      AND (@TeamScopeUserId IS NULL OR ContractorId IN
            (SELECT ContractorId FROM dbo.Contractor WHERE AccountManagerUserId = @TeamScopeUserId));

    IF @StatusId IS NULL RETURN 1;

    DECLARE @ShowFindings BIT = CASE WHEN @ContractorId IS NULL OR @StatusId = 5 THEN 1 ELSE 0 END;

    -- 1. header
    SELECT c.ClaimId, c.ContractorId, k.Name AS ContractorName,
           c.HomeownerName, c.ClaimNumber, c.InsuranceCarrier, c.PropertyAddress,
           c.StatusId, s.Code AS StatusCode, s.Name AS StatusName,
           c.SubmittedByUserId, sb.DisplayName AS SubmittedByName,
           c.AssignedToUserId,  au.DisplayName AS AssignedToName,
           c.CreatedAt, c.SubmittedAt, c.FindingsSentAt, c.LastUpdatedAt,
           CASE WHEN @ShowFindings = 1 THEN t.Total END AS TotalSavings
    FROM dbo.Claim c
    JOIN dbo.Contractor k  ON k.ContractorId = c.ContractorId
    JOIN dbo.ClaimStatus s ON s.StatusId = c.StatusId
    JOIN dbo.AppUser sb    ON sb.UserId = c.SubmittedByUserId
    LEFT JOIN dbo.AppUser au ON au.UserId = c.AssignedToUserId
    OUTER APPLY (SELECT SUM(Amount) AS Total FROM dbo.Finding WHERE ClaimId = c.ClaimId AND IsDeleted = 0) t
    WHERE c.ClaimId = @ClaimId;

    -- 2. files
    SELECT f.ClaimFileId, f.FileTypeId, ft.Code AS FileTypeCode, f.OriginalFileName,
           f.ContentType, f.SizeBytes, f.UploadedAt, u.DisplayName AS UploadedByName
    FROM dbo.ClaimFile f
    JOIN dbo.FileType ft ON ft.FileTypeId = f.FileTypeId
    JOIN dbo.AppUser u   ON u.UserId = f.UploadedByUserId
    WHERE f.ClaimId = @ClaimId AND f.IsDeleted = 0 AND f.IsUploaded = 1
    ORDER BY f.FileTypeId, f.UploadedAt, f.ClaimFileId;

    -- 3. findings
    SELECT f.FindingId, f.Description, f.Amount, f.ItemType, f.ExistingQty, f.CorrectedQty,
           f.Unit, f.UnitPrice, f.Priority, f.Evidence, f.VerifyNote, f.Source, f.SortOrder,
           f.CreatedAt, u.DisplayName AS CreatedByName
    FROM dbo.Finding f
    JOIN dbo.AppUser u ON u.UserId = f.CreatedByUserId
    WHERE f.ClaimId = @ClaimId AND f.IsDeleted = 0 AND @ShowFindings = 1
    ORDER BY f.SortOrder, f.FindingId;

    -- 4. events (timeline)
    SELECT e.ClaimEventId, e.EventType, e.FromStatusId, e.ToStatusId, e.Message,
           e.IsInternal, e.CreatedAt, u.DisplayName AS ActorName
    FROM dbo.ClaimEvent e
    LEFT JOIN dbo.AppUser u ON u.UserId = e.ActorUserId
    WHERE e.ClaimId = @ClaimId AND (@ContractorId IS NULL OR e.IsInternal = 0)
    ORDER BY e.CreatedAt, e.ClaimEventId;

    -- 5. links
    SELECT l.ClaimLinkId, l.Url, l.Label, l.CreatedAt, u.DisplayName AS AddedByName
    FROM dbo.ClaimLink l
    JOIN dbo.AppUser u ON u.UserId = l.AddedByUserId
    WHERE l.ClaimId = @ClaimId AND l.IsDeleted = 0
    ORDER BY l.CreatedAt, l.ClaimLinkId;

    RETURN 0;
END
GO

/* Lets the API record things that happen outside SQL, mainly emails:
   TeamNotified (internal), ContractorNotified. No status change. */
CREATE OR ALTER PROCEDURE dbo.ClaimEventCreate
    @ClaimId     INT,
    @EventType   VARCHAR(30),
    @Message     NVARCHAR(2000) = NULL,
    @IsInternal  BIT = 1,
    @ActorUserId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.Claim WHERE ClaimId = @ClaimId) RETURN 1;

    INSERT dbo.ClaimEvent (ClaimId, EventType, Message, IsInternal, ActorUserId)
    VALUES (@ClaimId, @EventType, @Message, @IsInternal, @ActorUserId);

    RETURN 0;
END
GO
