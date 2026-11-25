SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* ============================================================
   Savings-review findings (team only). Editable while the claim is
   Submitted, InReview or InfoRequested; frozen once FindingsSent.
   Adding the first finding to a Submitted claim moves it to InReview,
   as the mock does.
   @TeamScopeUserId (no default): a Reviewer's UserId limits these to the
   companies they manage; NULL for admins.
   Return codes: 0 OK, 1 NotFound, 2 InvalidState, 3 ValidationFailed
   ============================================================ */

CREATE OR ALTER PROCEDURE dbo.FindingCreate
    @ClaimId      INT,
    @UserId       INT,
    @Description  NVARCHAR(1000),
    @Amount       DECIMAL(12,2) = NULL,
    @ItemType     VARCHAR(20) = NULL,
    @ExistingQty  DECIMAL(12,2) = NULL,
    @CorrectedQty DECIMAL(12,2) = NULL,
    @Unit         NVARCHAR(20) = NULL,
    @UnitPrice    DECIMAL(12,2) = NULL,
    @Priority     TINYINT = NULL,
    @Evidence     NVARCHAR(2000) = NULL,
    @VerifyNote   NVARCHAR(1000) = NULL,
    @Source       VARCHAR(10) = 'Manual',
    @TeamScopeUserId INT,
    @FindingId    INT = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @StatusId TINYINT;

    SET @Description = LTRIM(RTRIM(@Description));
    IF LEN(ISNULL(@Description, '')) = 0 OR @Amount < 0 RETURN 3;

    BEGIN TRAN;

    SELECT @StatusId = StatusId
    FROM dbo.Claim WITH (UPDLOCK, HOLDLOCK)
    WHERE ClaimId = @ClaimId AND IsDeleted = 0 AND StatusId > 1
      AND (@TeamScopeUserId IS NULL OR ContractorId IN
            (SELECT ContractorId FROM dbo.Contractor WHERE AccountManagerUserId = @TeamScopeUserId));

    IF @StatusId IS NULL          BEGIN ROLLBACK; RETURN 1; END
    IF @StatusId NOT IN (2, 3, 4) BEGIN ROLLBACK; RETURN 2; END

    INSERT dbo.Finding (ClaimId, Description, Amount, ItemType, ExistingQty, CorrectedQty, Unit,
                        UnitPrice, Priority, Evidence, VerifyNote, Source, SortOrder, CreatedByUserId)
    VALUES (@ClaimId, @Description, @Amount, @ItemType, @ExistingQty, @CorrectedQty, @Unit,
            @UnitPrice, @Priority, @Evidence, @VerifyNote, @Source,
            (SELECT ISNULL(MAX(SortOrder), 0) + 1 FROM dbo.Finding WHERE ClaimId = @ClaimId),
            @UserId);
    SET @FindingId = SCOPE_IDENTITY();

    IF @StatusId = 2
    BEGIN
        UPDATE dbo.Claim SET StatusId = 3, LastUpdatedAt = SYSUTCDATETIME() WHERE ClaimId = @ClaimId;
        INSERT dbo.ClaimEvent (ClaimId, EventType, FromStatusId, ToStatusId, ActorUserId)
        VALUES (@ClaimId, 'StatusChanged', 2, 3, @UserId);
    END
    ELSE
        UPDATE dbo.Claim SET LastUpdatedAt = SYSUTCDATETIME() WHERE ClaimId = @ClaimId;

    COMMIT;
    RETURN 0;
END
GO

CREATE OR ALTER PROCEDURE dbo.FindingUpdate
    @FindingId    INT,
    @ClaimId      INT,
    @UserId       INT,
    @Description  NVARCHAR(1000),
    @Amount       DECIMAL(12,2) = NULL,
    @ItemType     VARCHAR(20) = NULL,
    @ExistingQty  DECIMAL(12,2) = NULL,
    @CorrectedQty DECIMAL(12,2) = NULL,
    @Unit         NVARCHAR(20) = NULL,
    @UnitPrice    DECIMAL(12,2) = NULL,
    @Priority     TINYINT = NULL,
    @Evidence     NVARCHAR(2000) = NULL,
    @VerifyNote   NVARCHAR(1000) = NULL,
    @SortOrder    INT = NULL,
    @TeamScopeUserId INT
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @StatusId TINYINT;

    SET @Description = LTRIM(RTRIM(@Description));
    IF LEN(ISNULL(@Description, '')) = 0 OR @Amount < 0 RETURN 3;

    SELECT @StatusId = c.StatusId
    FROM dbo.Finding f
    JOIN dbo.Claim c ON c.ClaimId = f.ClaimId
    WHERE f.FindingId = @FindingId AND f.ClaimId = @ClaimId AND f.IsDeleted = 0
      AND c.IsDeleted = 0 AND c.StatusId > 1
      AND (@TeamScopeUserId IS NULL OR c.ContractorId IN
            (SELECT ContractorId FROM dbo.Contractor WHERE AccountManagerUserId = @TeamScopeUserId));

    IF @StatusId IS NULL RETURN 1;

    UPDATE f
    SET Description = @Description, Amount = @Amount, ItemType = @ItemType,
        ExistingQty = @ExistingQty, CorrectedQty = @CorrectedQty, Unit = @Unit,
        UnitPrice = @UnitPrice, Priority = @Priority, Evidence = @Evidence,
        VerifyNote = @VerifyNote, SortOrder = COALESCE(@SortOrder, f.SortOrder),
        UpdatedByUserId = @UserId, UpdatedAt = SYSUTCDATETIME()
    FROM dbo.Finding f
    JOIN dbo.Claim c ON c.ClaimId = f.ClaimId
    WHERE f.FindingId = @FindingId AND c.StatusId IN (2, 3, 4);   -- re-checked at write time

    RETURN CASE WHEN @@ROWCOUNT = 0 THEN 2 ELSE 0 END;
END
GO

CREATE OR ALTER PROCEDURE dbo.FindingDelete
    @FindingId       INT,
    @ClaimId         INT,
    @UserId          INT,
    @TeamScopeUserId INT
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.Finding f JOIN dbo.Claim c ON c.ClaimId = f.ClaimId
                   WHERE f.FindingId = @FindingId AND f.ClaimId = @ClaimId AND f.IsDeleted = 0
                     AND c.IsDeleted = 0 AND c.StatusId > 1
                     AND (@TeamScopeUserId IS NULL OR c.ContractorId IN
                           (SELECT ContractorId FROM dbo.Contractor WHERE AccountManagerUserId = @TeamScopeUserId)))
        RETURN 1;

    UPDATE f
    SET IsDeleted = 1, UpdatedByUserId = @UserId, UpdatedAt = SYSUTCDATETIME()
    FROM dbo.Finding f
    JOIN dbo.Claim c ON c.ClaimId = f.ClaimId
    WHERE f.FindingId = @FindingId AND c.StatusId IN (2, 3, 4);

    RETURN CASE WHEN @@ROWCOUNT = 0 THEN 2 ELSE 0 END;
END
GO
