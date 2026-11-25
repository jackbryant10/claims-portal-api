SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* ============================================================
   Sign-up invites. See the Invitation table comment in the schema.
   Team procs take @TeamScopeUserId (no default): a Reviewer's UserId limits
   them to invites for the companies they manage, and they can never see or
   create Reviewer/Admin invites. NULL for admins.
   The redeem procs (GetUsableByToken, Claim, Release) are called by the API
   for a signed-in user who has no role yet, so they take no scope.
   Return codes: 0 OK, 1 NotFound, 2 InvalidState, 3 ValidationFailed
   ============================================================ */

/*
 Creates an invite, and for a Contractor invite either joins an existing
 company (@ContractorId) or creates a new one (@CompanyName, managed by
 @AccountManagerUserId; its contact email is the invitee's). Returns:
   1 the company does not exist, is inactive or is outside the scope
   2 the email already has an active account or a usable invite
   3 bad role/company combination, or the account manager is not an active
     team member (a reviewer can only create companies they manage)
*/
CREATE OR ALTER PROCEDURE dbo.InvitationCreate
    @Email                NVARCHAR(256),
    @Name                 NVARCHAR(200) = NULL,
    @Role                 VARCHAR(20),
    @ContractorId         INT = NULL,
    @CompanyName          NVARCHAR(200) = NULL,
    @AccountManagerUserId INT = NULL,
    @InvitedByUserId      INT,
    @TokenHash            BINARY(32),
    @ExpiresAt            DATETIME2(3),
    @TeamScopeUserId      INT,
    @InvitationId         INT = NULL OUTPUT,
    @NewContractorId      INT = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    SET @Email       = LOWER(LTRIM(RTRIM(@Email)));
    SET @Name        = NULLIF(LTRIM(RTRIM(@Name)), N'');
    SET @CompanyName = NULLIF(LTRIM(RTRIM(@CompanyName)), N'');

    IF LEN(ISNULL(@Email, N'')) = 0 OR @Role NOT IN ('Contractor', 'Reviewer', 'Admin') RETURN 3;
    IF @TeamScopeUserId IS NOT NULL AND @Role <> 'Contractor' RETURN 3;           -- reviewers invite contractors only
    IF @Role = 'Contractor' AND (@ContractorId IS NULL AND @CompanyName IS NULL
                              OR @ContractorId IS NOT NULL AND @CompanyName IS NOT NULL) RETURN 3;
    IF @Role <> 'Contractor' AND (@ContractorId IS NOT NULL OR @CompanyName IS NOT NULL) RETURN 3;

    IF @ContractorId IS NOT NULL
       AND NOT EXISTS (SELECT 1 FROM dbo.Contractor
                       WHERE ContractorId = @ContractorId AND IsActive = 1
                         AND (@TeamScopeUserId IS NULL OR AccountManagerUserId = @TeamScopeUserId))
        RETURN 1;

    IF @CompanyName IS NOT NULL
       AND (NOT EXISTS (SELECT 1 FROM dbo.AppUser
                        WHERE UserId = @AccountManagerUserId AND Role IN ('Reviewer', 'Admin') AND IsActive = 1)
            OR (@TeamScopeUserId IS NOT NULL AND @AccountManagerUserId <> @TeamScopeUserId))
        RETURN 3;

    BEGIN TRAN;

    IF EXISTS (SELECT 1 FROM dbo.Invitation WITH (UPDLOCK, HOLDLOCK)
               WHERE Email = @Email AND RedeemedAt IS NULL AND RevokedAt IS NULL AND ExpiresAt > SYSUTCDATETIME())
       OR EXISTS (SELECT 1 FROM dbo.AppUser WHERE Email = @Email AND IsActive = 1)
    BEGIN ROLLBACK; RETURN 2; END

    IF @CompanyName IS NOT NULL
    BEGIN
        INSERT dbo.Contractor (Name, Email, AccountManagerUserId)
        VALUES (@CompanyName, @Email, @AccountManagerUserId);
        SET @ContractorId = SCOPE_IDENTITY();
        SET @NewContractorId = @ContractorId;
    END

    INSERT dbo.Invitation (TokenHash, Email, Name, Role, ContractorId, InvitedByUserId, ExpiresAt)
    VALUES (@TokenHash, @Email, @Name, @Role, @ContractorId, @InvitedByUserId, @ExpiresAt);
    SET @InvitationId = SCOPE_IDENTITY();

    COMMIT;
    RETURN 0;
END
GO

/* Open invites (not redeemed or revoked), newest first. IsExpired ones can be resent. */
CREATE OR ALTER PROCEDURE dbo.InvitationGetOpen
    @TeamScopeUserId INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT i.InvitationId, i.Email, i.Name, i.Role, i.ContractorId, k.Name AS ContractorName,
           u.DisplayName AS InvitedByName, i.CreatedAt, i.ExpiresAt,
           CAST(CASE WHEN i.ExpiresAt <= SYSUTCDATETIME() THEN 1 ELSE 0 END AS BIT) AS IsExpired
    FROM dbo.Invitation i
    LEFT JOIN dbo.Contractor k ON k.ContractorId = i.ContractorId
    JOIN dbo.AppUser u         ON u.UserId = i.InvitedByUserId
    WHERE i.RedeemedAt IS NULL AND i.RevokedAt IS NULL
      AND (@TeamScopeUserId IS NULL OR k.AccountManagerUserId = @TeamScopeUserId)
    ORDER BY i.CreatedAt DESC, i.InvitationId DESC;
END
GO

/* One open invite, scoped like InvitationGetOpen. Returns 1 when not visible. */
CREATE OR ALTER PROCEDURE dbo.InvitationGetById
    @InvitationId    INT,
    @TeamScopeUserId INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT i.InvitationId, i.Email, i.Name, i.Role, i.ContractorId, k.Name AS ContractorName,
           u.DisplayName AS InvitedByName, i.CreatedAt, i.ExpiresAt,
           CAST(CASE WHEN i.ExpiresAt <= SYSUTCDATETIME() THEN 1 ELSE 0 END AS BIT) AS IsExpired
    FROM dbo.Invitation i
    LEFT JOIN dbo.Contractor k ON k.ContractorId = i.ContractorId
    JOIN dbo.AppUser u         ON u.UserId = i.InvitedByUserId
    WHERE i.InvitationId = @InvitationId AND i.RedeemedAt IS NULL AND i.RevokedAt IS NULL
      AND (@TeamScopeUserId IS NULL OR k.AccountManagerUserId = @TeamScopeUserId);

    RETURN CASE WHEN @@ROWCOUNT = 0 THEN 1 ELSE 0 END;
END
GO

/* The invite behind a link, if it can still be used (open, unexpired, company
   still active). Anonymous lookup for the join page, and the redeem step. */
CREATE OR ALTER PROCEDURE dbo.InvitationGetUsableByToken
    @TokenHash BINARY(32)
AS
BEGIN
    SET NOCOUNT ON;

    SELECT i.InvitationId, i.Email, i.Name, i.Role, i.ContractorId, k.Name AS ContractorName,
           u.DisplayName AS InvitedByName, i.CreatedAt, i.ExpiresAt,
           CAST(0 AS BIT) AS IsExpired
    FROM dbo.Invitation i
    LEFT JOIN dbo.Contractor k ON k.ContractorId = i.ContractorId
    JOIN dbo.AppUser u         ON u.UserId = i.InvitedByUserId
    WHERE i.TokenHash = @TokenHash
      AND i.RedeemedAt IS NULL AND i.RevokedAt IS NULL AND i.ExpiresAt > SYSUTCDATETIME()
      AND (i.ContractorId IS NULL OR k.IsActive = 1);
END
GO

/* New link for an open invite (the old link stops working) and a fresh expiry. */
CREATE OR ALTER PROCEDURE dbo.InvitationRefresh
    @InvitationId    INT,
    @TokenHash       BINARY(32),
    @ExpiresAt       DATETIME2(3),
    @TeamScopeUserId INT
AS
BEGIN
    SET NOCOUNT ON;

    UPDATE i
    SET TokenHash = @TokenHash, ExpiresAt = @ExpiresAt
    FROM dbo.Invitation i
    LEFT JOIN dbo.Contractor k ON k.ContractorId = i.ContractorId
    WHERE i.InvitationId = @InvitationId AND i.RedeemedAt IS NULL AND i.RevokedAt IS NULL
      AND (@TeamScopeUserId IS NULL OR k.AccountManagerUserId = @TeamScopeUserId);

    RETURN CASE WHEN @@ROWCOUNT = 0 THEN 1 ELSE 0 END;
END
GO

CREATE OR ALTER PROCEDURE dbo.InvitationRevoke
    @InvitationId    INT,
    @UserId          INT,
    @TeamScopeUserId INT
AS
BEGIN
    SET NOCOUNT ON;

    UPDATE i
    SET RevokedAt = SYSUTCDATETIME(), RevokedByUserId = @UserId
    FROM dbo.Invitation i
    LEFT JOIN dbo.Contractor k ON k.ContractorId = i.ContractorId
    WHERE i.InvitationId = @InvitationId AND i.RedeemedAt IS NULL AND i.RevokedAt IS NULL
      AND (@TeamScopeUserId IS NULL OR k.AccountManagerUserId = @TeamScopeUserId);

    RETURN CASE WHEN @@ROWCOUNT = 0 THEN 1 ELSE 0 END;
END
GO

/* Marks a usable invite as used by @AuthId, before the API updates Auth0, so two
   people can never both redeem it. Returns 2 if it is no longer usable. */
CREATE OR ALTER PROCEDURE dbo.InvitationClaim
    @InvitationId INT,
    @AuthId       VARCHAR(100)
AS
BEGIN
    SET NOCOUNT ON;

    UPDATE dbo.Invitation
    SET RedeemedAt = SYSUTCDATETIME(), RedeemedByAuthId = @AuthId
    WHERE InvitationId = @InvitationId
      AND RedeemedAt IS NULL AND RevokedAt IS NULL AND ExpiresAt > SYSUTCDATETIME();

    RETURN CASE WHEN @@ROWCOUNT = 0 THEN 2 ELSE 0 END;
END
GO

/* Undoes InvitationClaim when the Auth0 update failed, so the link works on retry. */
CREATE OR ALTER PROCEDURE dbo.InvitationRelease
    @InvitationId INT,
    @AuthId       VARCHAR(100)
AS
BEGIN
    SET NOCOUNT ON;

    UPDATE dbo.Invitation
    SET RedeemedAt = NULL, RedeemedByAuthId = NULL
    WHERE InvitationId = @InvitationId AND RedeemedByAuthId = @AuthId;

    RETURN 0;
END
GO
