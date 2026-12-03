SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* ============================================================
   Team-side (Reviewer/Admin) procs. The API policy restricts these to team
   roles; none of them take @ContractorId. Drafts are invisible to the team.
   @TeamScopeUserId (no default): a Reviewer's UserId limits every proc to the
   companies they manage (Contractor.AccountManagerUserId); NULL for admins.
   A claim outside the scope answers 1 NotFound, so its existence never leaks.
   Return codes: 0 OK, 1 NotFound, 2 InvalidState, 3 ValidationFailed
   ============================================================ */

/* Team sidebar ("Incoming claims"). Every filter is optional.
   @StatusId NULL = everything except Draft. */
CREATE OR ALTER PROCEDURE dbo.ClaimGetListForTeam
    @StatusId         TINYINT = NULL,
    @AssignedToUserId INT = NULL,
    @ContractorId     INT = NULL,
    @Search           NVARCHAR(100) = NULL,    -- homeowner or carrier claim number
    @TeamScopeUserId  INT
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Like NVARCHAR(102) = CASE WHEN NULLIF(LTRIM(RTRIM(@Search)), '') IS NULL THEN NULL
                                       ELSE N'%' + LTRIM(RTRIM(@Search)) + N'%' END;

    SELECT c.ClaimId, c.ContractorId, k.Name AS ContractorName,
           c.HomeownerName, c.ClaimNumber, c.InsuranceCarrier,
           c.StatusId, s.Code AS StatusCode, s.Name AS StatusName,
           c.AssignedToUserId, au.DisplayName AS AssignedToName,
           c.SubmittedAt, c.LastUpdatedAt,
           fc.PhotoCount, fn.FindingCount, fn.Total AS TotalSavings
    FROM dbo.Claim c
    JOIN dbo.Contractor k  ON k.ContractorId = c.ContractorId
    JOIN dbo.ClaimStatus s ON s.StatusId = c.StatusId
    LEFT JOIN dbo.AppUser au ON au.UserId = c.AssignedToUserId
    OUTER APPLY (SELECT COUNT(*) AS PhotoCount FROM dbo.ClaimFile
                 WHERE ClaimId = c.ClaimId AND FileTypeId = 3 AND IsUploaded = 1 AND IsDeleted = 0) fc
    OUTER APPLY (SELECT COUNT(*) AS FindingCount, SUM(Amount) AS Total FROM dbo.Finding
                 WHERE ClaimId = c.ClaimId AND IsDeleted = 0) fn
    WHERE c.IsDeleted = 0 AND c.StatusId > 1
      AND (@TeamScopeUserId IS NULL OR k.AccountManagerUserId = @TeamScopeUserId)
      AND (@StatusId IS NULL OR c.StatusId = @StatusId)
      AND (@AssignedToUserId IS NULL OR c.AssignedToUserId = @AssignedToUserId)
      AND (@ContractorId IS NULL OR c.ContractorId = @ContractorId)
      AND (@Like IS NULL OR c.HomeownerName LIKE @Like OR c.ClaimNumber LIKE @Like)
    ORDER BY CASE WHEN c.StatusId = 5 THEN 1 ELSE 0 END, c.SubmittedAt, c.ClaimId
    OPTION (RECOMPILE);   -- catch-all filters: plan per parameter set
END
GO

/* Assign (or with NULL, unassign) a reviewer. Picking up a Submitted claim
   moves it to InReview. The assignee must be able to see the claim: an active
   admin, or the active reviewer who manages the claim's company (else 3). */
CREATE OR ALTER PROCEDURE dbo.ClaimAssign
    @ClaimId          INT,
    @AssignedToUserId INT = NULL,
    @UserId           INT,
    @TeamScopeUserId  INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @StatusId TINYINT, @NewStatus TINYINT, @ContractorId INT, @Name NVARCHAR(200);

    BEGIN TRAN;

    -- Scope first, so an out-of-scope claim is NotFound whatever the assignee.
    SELECT @StatusId = StatusId, @ContractorId = ContractorId
    FROM dbo.Claim WITH (UPDLOCK, HOLDLOCK)
    WHERE ClaimId = @ClaimId AND IsDeleted = 0 AND StatusId > 1
      AND (@TeamScopeUserId IS NULL OR ContractorId IN
            (SELECT ContractorId FROM dbo.Contractor WHERE AccountManagerUserId = @TeamScopeUserId));

    IF @StatusId IS NULL BEGIN ROLLBACK; RETURN 1; END
    IF @StatusId = 5     BEGIN ROLLBACK; RETURN 2; END

    IF @AssignedToUserId IS NOT NULL
    BEGIN
        SELECT @Name = u.DisplayName
        FROM dbo.AppUser u
        WHERE u.UserId = @AssignedToUserId AND u.IsActive = 1
          AND (u.Role = 'Admin'
               OR (u.Role = 'Reviewer' AND EXISTS (SELECT 1 FROM dbo.Contractor k
                                                   WHERE k.ContractorId = @ContractorId
                                                     AND k.AccountManagerUserId = u.UserId)));
        IF @@ROWCOUNT = 0 BEGIN ROLLBACK; RETURN 3; END
    END

    SET @NewStatus = CASE WHEN @StatusId = 2 AND @AssignedToUserId IS NOT NULL THEN 3 ELSE @StatusId END;

    UPDATE dbo.Claim
    SET AssignedToUserId = @AssignedToUserId, StatusId = @NewStatus, LastUpdatedAt = SYSUTCDATETIME()
    WHERE ClaimId = @ClaimId;

    INSERT dbo.ClaimEvent (ClaimId, EventType, FromStatusId, ToStatusId, Message, IsInternal, ActorUserId)
    VALUES (@ClaimId, 'Assigned', @StatusId, @NewStatus, COALESCE(@Name, N'Unassigned'), 1, @UserId);

    IF @NewStatus <> @StatusId
        INSERT dbo.ClaimEvent (ClaimId, EventType, FromStatusId, ToStatusId, ActorUserId)
        VALUES (@ClaimId, 'StatusChanged', @StatusId, @NewStatus, @UserId);

    COMMIT;
    RETURN 0;
END
GO

/* Submitted/InReview -> InfoRequested. @Message is what the contractor sees. */
CREATE OR ALTER PROCEDURE dbo.ClaimRequestInfo
    @ClaimId         INT,
    @UserId          INT,
    @Message         NVARCHAR(2000),
    @TeamScopeUserId INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @StatusId TINYINT;

    SET @Message = LTRIM(RTRIM(@Message));
    IF LEN(ISNULL(@Message, '')) = 0 RETURN 3;

    BEGIN TRAN;

    SELECT @StatusId = StatusId
    FROM dbo.Claim WITH (UPDLOCK, HOLDLOCK)
    WHERE ClaimId = @ClaimId AND IsDeleted = 0 AND StatusId > 1
      AND (@TeamScopeUserId IS NULL OR ContractorId IN
            (SELECT ContractorId FROM dbo.Contractor WHERE AccountManagerUserId = @TeamScopeUserId));

    IF @StatusId IS NULL            BEGIN ROLLBACK; RETURN 1; END
    IF @StatusId NOT IN (2, 3)      BEGIN ROLLBACK; RETURN 2; END

    UPDATE dbo.Claim SET StatusId = 4, LastUpdatedAt = SYSUTCDATETIME() WHERE ClaimId = @ClaimId;

    INSERT dbo.ClaimEvent (ClaimId, EventType, FromStatusId, ToStatusId, Message, ActorUserId)
    VALUES (@ClaimId, 'InfoRequested', @StatusId, 4, @Message, @UserId);

    COMMIT;
    RETURN 0;
END
GO

/* -> FindingsSent. Needs at least one finding. After this the findings are
   read-only and visible to the contractor. The API then emails the contractor
   and logs ClaimEventCreate('ContractorNotified'). */
CREATE OR ALTER PROCEDURE dbo.ClaimSendFindings
    @ClaimId         INT,
    @UserId          INT,
    @TeamScopeUserId INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @StatusId TINYINT;

    BEGIN TRAN;

    SELECT @StatusId = StatusId
    FROM dbo.Claim WITH (UPDLOCK, HOLDLOCK)
    WHERE ClaimId = @ClaimId AND IsDeleted = 0 AND StatusId > 1
      AND (@TeamScopeUserId IS NULL OR ContractorId IN
            (SELECT ContractorId FROM dbo.Contractor WHERE AccountManagerUserId = @TeamScopeUserId));

    IF @StatusId IS NULL          BEGIN ROLLBACK; RETURN 1; END
    IF @StatusId NOT IN (2, 3, 4) BEGIN ROLLBACK; RETURN 2; END
    IF NOT EXISTS (SELECT 1 FROM dbo.Finding WHERE ClaimId = @ClaimId AND IsDeleted = 0)
                                  BEGIN ROLLBACK; RETURN 3; END

    UPDATE dbo.Claim
    SET StatusId = 5, FindingsSentAt = SYSUTCDATETIME(), FindingsSentByUserId = @UserId,
        LastUpdatedAt = SYSUTCDATETIME()
    WHERE ClaimId = @ClaimId;

    INSERT dbo.ClaimEvent (ClaimId, EventType, FromStatusId, ToStatusId, ActorUserId)
    VALUES (@ClaimId, 'FindingsSent', @StatusId, 5, @UserId);

    COMMIT;
    RETURN 0;
END
GO
