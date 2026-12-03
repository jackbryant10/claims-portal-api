SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* ============================================================
   Contractor companies. Create/update/reassign are admin only (enforced by
   the API policy). Reads are team-wide, and @TeamScopeUserId (no default)
   limits a Reviewer to the companies they manage; NULL for admins and for
   system callers (notifications, invites).
   Return codes: 0 OK, 1 NotFound, 3 ValidationFailed
   ============================================================ */

/* @AccountManagerUserId, when given, must be an active Reviewer or Admin. */
CREATE OR ALTER PROCEDURE dbo.ContractorCreate
    @Name                 NVARCHAR(200),
    @Email                NVARCHAR(256) = NULL,
    @Phone                VARCHAR(30) = NULL,
    @AccountManagerUserId INT = NULL,
    @ContractorId         INT = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT ON;

    SET @Name = LTRIM(RTRIM(@Name));
    IF LEN(@Name) = 0 RETURN 3;

    IF @AccountManagerUserId IS NOT NULL
       AND NOT EXISTS (SELECT 1 FROM dbo.AppUser
                       WHERE UserId = @AccountManagerUserId AND Role IN ('Reviewer', 'Admin') AND IsActive = 1)
        RETURN 3;

    INSERT dbo.Contractor (Name, Email, Phone, AccountManagerUserId)
    VALUES (@Name, @Email, @Phone, @AccountManagerUserId);
    SET @ContractorId = SCOPE_IDENTITY();
    RETURN 0;
END
GO

/* Name/contact/active only. The account manager changes through
   ContractorSetAccountManager, which also tidies up claim assignments. */
CREATE OR ALTER PROCEDURE dbo.ContractorUpdate
    @ContractorId INT,
    @Name         NVARCHAR(200),
    @Email        NVARCHAR(256) = NULL,
    @Phone        VARCHAR(30) = NULL,
    @IsActive     BIT = 1
AS
BEGIN
    SET NOCOUNT ON;

    SET @Name = LTRIM(RTRIM(@Name));
    IF LEN(@Name) = 0 RETURN 3;

    UPDATE dbo.Contractor
    SET Name = @Name, Email = @Email, Phone = @Phone, IsActive = @IsActive,
        LastUpdatedAt = SYSUTCDATETIME()
    WHERE ContractorId = @ContractorId;

    RETURN CASE WHEN @@ROWCOUNT = 0 THEN 1 ELSE 0 END;
END
GO

/* Hands a company (and so all its claims) to another team member, or with
   NULL leaves it unassigned (admins only). Open claims assigned to a reviewer
   who can no longer see them go back to unassigned, with an internal event. */
CREATE OR ALTER PROCEDURE dbo.ContractorSetAccountManager
    @ContractorId         INT,
    @AccountManagerUserId INT = NULL,
    @UserId               INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @AccountManagerUserId IS NOT NULL
       AND NOT EXISTS (SELECT 1 FROM dbo.AppUser
                       WHERE UserId = @AccountManagerUserId AND Role IN ('Reviewer', 'Admin') AND IsActive = 1)
        RETURN 3;

    BEGIN TRAN;

    UPDATE dbo.Contractor
    SET AccountManagerUserId = @AccountManagerUserId, LastUpdatedAt = SYSUTCDATETIME()
    WHERE ContractorId = @ContractorId;

    IF @@ROWCOUNT = 0 BEGIN ROLLBACK; RETURN 1; END

    DECLARE @Cleared TABLE (ClaimId INT NOT NULL, StatusId TINYINT NOT NULL);

    UPDATE c
    SET AssignedToUserId = NULL, LastUpdatedAt = SYSUTCDATETIME()
    OUTPUT inserted.ClaimId, inserted.StatusId INTO @Cleared (ClaimId, StatusId)
    FROM dbo.Claim c
    JOIN dbo.AppUser u ON u.UserId = c.AssignedToUserId
    WHERE c.ContractorId = @ContractorId AND c.IsDeleted = 0 AND c.StatusId IN (2, 3, 4)
      AND u.Role = 'Reviewer'
      AND (@AccountManagerUserId IS NULL OR u.UserId <> @AccountManagerUserId);

    INSERT dbo.ClaimEvent (ClaimId, EventType, FromStatusId, ToStatusId, Message, IsInternal, ActorUserId)
    SELECT ClaimId, 'Assigned', StatusId, StatusId, N'Unassigned (company reassigned)', 1, @UserId
    FROM @Cleared;

    COMMIT;
    RETURN 0;
END
GO

CREATE OR ALTER PROCEDURE dbo.ContractorGetAll
    @IncludeInactive BIT = 0,
    @TeamScopeUserId INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT c.ContractorId, c.Name, c.Email, c.Phone, c.IsActive, c.CreatedAt,
           c.AccountManagerUserId, am.DisplayName AS AccountManagerName, am.Email AS AccountManagerEmail,
           (SELECT COUNT(*) FROM dbo.AppUser u WHERE u.ContractorId = c.ContractorId AND u.IsActive = 1) AS UserCount,
           (SELECT COUNT(*) FROM dbo.Claim  cl WHERE cl.ContractorId = c.ContractorId AND cl.IsDeleted = 0) AS ClaimCount
    FROM dbo.Contractor c
    LEFT JOIN dbo.AppUser am ON am.UserId = c.AccountManagerUserId
    WHERE (@IncludeInactive = 1 OR c.IsActive = 1)
      AND (@TeamScopeUserId IS NULL OR c.AccountManagerUserId = @TeamScopeUserId)
    ORDER BY c.Name;
END
GO

CREATE OR ALTER PROCEDURE dbo.ContractorGetById
    @ContractorId    INT,
    @TeamScopeUserId INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT c.ContractorId, c.Name, c.Email, c.Phone, c.IsActive, c.CreatedAt,
           c.AccountManagerUserId, am.DisplayName AS AccountManagerName, am.Email AS AccountManagerEmail,
           (SELECT COUNT(*) FROM dbo.AppUser u WHERE u.ContractorId = c.ContractorId AND u.IsActive = 1) AS UserCount,
           (SELECT COUNT(*) FROM dbo.Claim  cl WHERE cl.ContractorId = c.ContractorId AND cl.IsDeleted = 0) AS ClaimCount
    FROM dbo.Contractor c
    LEFT JOIN dbo.AppUser am ON am.UserId = c.AccountManagerUserId
    WHERE c.ContractorId = @ContractorId
      AND (@TeamScopeUserId IS NULL OR c.AccountManagerUserId = @TeamScopeUserId);

    RETURN CASE WHEN @@ROWCOUNT = 0 THEN 1 ELSE 0 END;
END
GO
