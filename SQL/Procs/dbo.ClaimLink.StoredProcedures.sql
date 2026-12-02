SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* ============================================================
   Claim links (contractor only). Same rules as contractor files: only the
   claim's company, only while it is Draft (1) or InfoRequested (4).
   @ContractorId always comes from the token. The API has already checked the
   address is an absolute http/https URL; the proc checks it is not empty.
   Return codes: 0 OK, 1 NotFound, 2 InvalidState, 3 ValidationFailed
   ============================================================ */

/* Returns 3 for an empty address, or when the claim already has 50 links. */
CREATE OR ALTER PROCEDURE dbo.ClaimLinkCreate
    @ClaimId      INT,
    @ContractorId INT,
    @UserId       INT,
    @Url          NVARCHAR(2000),
    @Label        NVARCHAR(200) = NULL,
    @ClaimLinkId  INT = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @StatusId TINYINT;

    SET @Url   = LTRIM(RTRIM(@Url));
    SET @Label = NULLIF(LTRIM(RTRIM(@Label)), N'');
    IF LEN(ISNULL(@Url, N'')) = 0 RETURN 3;

    BEGIN TRAN;

    SELECT @StatusId = StatusId
    FROM dbo.Claim WITH (UPDLOCK, HOLDLOCK)
    WHERE ClaimId = @ClaimId AND ContractorId = @ContractorId AND IsDeleted = 0;

    IF @StatusId IS NULL          BEGIN ROLLBACK; RETURN 1; END
    IF @StatusId NOT IN (1, 4)    BEGIN ROLLBACK; RETURN 2; END
    IF (SELECT COUNT(*) FROM dbo.ClaimLink WHERE ClaimId = @ClaimId AND IsDeleted = 0) >= 50
                                  BEGIN ROLLBACK; RETURN 3; END

    INSERT dbo.ClaimLink (ClaimId, Url, Label, AddedByUserId)
    VALUES (@ClaimId, @Url, @Label, @UserId);
    SET @ClaimLinkId = SCOPE_IDENTITY();

    INSERT dbo.ClaimEvent (ClaimId, EventType, Message, ActorUserId)
    VALUES (@ClaimId, 'LinkAdded', COALESCE(@Label, @Url), @UserId);

    UPDATE dbo.Claim SET LastUpdatedAt = SYSUTCDATETIME() WHERE ClaimId = @ClaimId;

    COMMIT;
    RETURN 0;
END
GO

/* Soft delete, while the claim is Draft or InfoRequested. */
CREATE OR ALTER PROCEDURE dbo.ClaimLinkDelete
    @ClaimLinkId  INT,
    @ClaimId      INT,
    @ContractorId INT,
    @UserId       INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @StatusId TINYINT, @What NVARCHAR(2000);

    SELECT @StatusId = c.StatusId, @What = COALESCE(l.Label, l.Url)
    FROM dbo.ClaimLink l
    JOIN dbo.Claim c ON c.ClaimId = l.ClaimId
    WHERE l.ClaimLinkId = @ClaimLinkId AND l.ClaimId = @ClaimId AND l.IsDeleted = 0
      AND c.ContractorId = @ContractorId AND c.IsDeleted = 0;

    IF @StatusId IS NULL       RETURN 1;
    IF @StatusId NOT IN (1, 4) RETURN 2;

    BEGIN TRAN;
    UPDATE dbo.ClaimLink SET IsDeleted = 1 WHERE ClaimLinkId = @ClaimLinkId;
    INSERT dbo.ClaimEvent (ClaimId, EventType, Message, ActorUserId)
    VALUES (@ClaimId, 'LinkRemoved', @What, @UserId);
    COMMIT;

    RETURN 0;
END
GO
