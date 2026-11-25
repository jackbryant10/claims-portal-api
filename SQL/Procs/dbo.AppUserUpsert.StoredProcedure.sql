SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/*
 Called by the API with values from the validated Auth0 token (sub, email,
 name, <namespace>/role, <namespace>/contractorId). Keeps dbo.AppUser
 in step with Auth0 and returns the local UserId the other procs need.
 Pass @ContractorId = NULL for Reviewer/Admin (CK_AppUser_ContractorScope).
 Returns 3 if a Contractor's company does not exist or is inactive.
*/
CREATE OR ALTER PROCEDURE dbo.AppUserUpsert
    @AuthId       VARCHAR(100),
    @Email        NVARCHAR(256) = NULL,
    @DisplayName  NVARCHAR(200) = NULL,
    @Role         VARCHAR(20),
    @ContractorId INT = NULL,
    @UserId       INT = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @Role <> 'Contractor' SET @ContractorId = NULL;

    IF @Role = 'Contractor'
       AND NOT EXISTS (SELECT 1 FROM dbo.Contractor WHERE ContractorId = @ContractorId AND IsActive = 1)
        RETURN 3;

    BEGIN TRAN;

    SELECT @UserId = UserId
    FROM dbo.AppUser WITH (UPDLOCK, HOLDLOCK)
    WHERE AuthId = @AuthId;

    IF @UserId IS NULL
    BEGIN
        INSERT dbo.AppUser (AuthId, Email, DisplayName, Role, ContractorId)
        VALUES (@AuthId, @Email, @DisplayName, @Role, @ContractorId);
        SET @UserId = SCOPE_IDENTITY();
    END
    ELSE
        UPDATE dbo.AppUser
        SET Email        = COALESCE(@Email, Email),
            DisplayName  = COALESCE(@DisplayName, DisplayName),
            Role         = @Role,
            ContractorId = @ContractorId,
            LastSeenAt   = SYSUTCDATETIME()
        WHERE UserId = @UserId;

    COMMIT;

    SELECT UserId, AuthId, Email, DisplayName, Role, ContractorId, IsActive
    FROM dbo.AppUser
    WHERE UserId = @UserId;

    RETURN 0;
END
GO

/* Active team users (Reviewer/Admin), for the "assign to" dropdown. */
CREATE OR ALTER PROCEDURE dbo.AppUserGetTeam
AS
BEGIN
    SET NOCOUNT ON;

    SELECT UserId, Email, DisplayName, Role
    FROM dbo.AppUser
    WHERE Role IN ('Reviewer', 'Admin') AND IsActive = 1
    ORDER BY DisplayName, UserId;
END
GO
