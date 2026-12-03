SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* ============================================================
   Claim file procs. Bytes live in Blob Storage (Azurite locally).
   Upload flow:
     1. API: ClaimFileCreate  -> row with IsUploaded = 0, API returns a write SAS URL
     2. Browser PUTs the file straight to Blob Storage
     3. API: ClaimFileMarkUploaded (after checking the blob exists and its size)
   @ContractorId = NULL means a team user. @TeamScopeUserId (no default) is a
   Reviewer's UserId, limiting the team to the companies they manage; NULL for
   admins and contractors.
   Contractors may change files in Draft (1) or InfoRequested (4).
   Team users may attach files in Submitted/InReview/InfoRequested (2-4).
   ============================================================ */

CREATE OR ALTER PROCEDURE dbo.ClaimFileCreate
    @ClaimId          INT,
    @ContractorId     INT = NULL,
    @UserId           INT,
    @FileTypeId       TINYINT,
    @OriginalFileName NVARCHAR(260),
    @BlobContainer    VARCHAR(63),
    @BlobName         NVARCHAR(400),
    @ContentType      VARCHAR(100),
    @TeamScopeUserId  INT,
    @ClaimFileId      INT = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @StatusId TINYINT;

    SELECT @StatusId = StatusId
    FROM dbo.Claim
    WHERE ClaimId = @ClaimId AND IsDeleted = 0
      AND (@ContractorId IS NULL OR ContractorId = @ContractorId)
      AND (@ContractorId IS NOT NULL OR StatusId > 1)       -- team never sees drafts
      AND (@TeamScopeUserId IS NULL OR ContractorId IN
            (SELECT ContractorId FROM dbo.Contractor WHERE AccountManagerUserId = @TeamScopeUserId));

    IF @StatusId IS NULL RETURN 1;
    IF (@ContractorId IS NOT NULL AND @StatusId NOT IN (1, 4))
    OR (@ContractorId IS NULL     AND @StatusId NOT IN (2, 3, 4)) RETURN 2;
    IF NOT EXISTS (SELECT 1 FROM dbo.FileType WHERE FileTypeId = @FileTypeId) RETURN 3;

    INSERT dbo.ClaimFile (ClaimId, FileTypeId, OriginalFileName, BlobContainer, BlobName, ContentType, UploadedByUserId)
    VALUES (@ClaimId, @FileTypeId, @OriginalFileName, @BlobContainer, @BlobName, @ContentType, @UserId);

    SET @ClaimFileId = SCOPE_IDENTITY();
    RETURN 0;
END
GO

/* Confirms the upload. For single-instance types (Eagle report, estimate) the
   previously active file is soft-deleted in the same transaction, so
   UX_ClaimFile_SingleType never sees two. */
CREATE OR ALTER PROCEDURE dbo.ClaimFileMarkUploaded
    @ClaimFileId     INT,
    @ClaimId         INT,
    @ContractorId    INT = NULL,
    @UserId          INT,
    @SizeBytes       BIGINT,
    @TeamScopeUserId INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @FileTypeId TINYINT, @IsSingle BIT, @IsUploaded BIT, @FileName NVARCHAR(260);

    BEGIN TRAN;

    -- Serialize completes per claim. The web app uploads several files at once, and
    -- without this two completes deadlock: each holds a U lock on its own ClaimFile
    -- row, and the single-type UPDATE below scans the clustered index into the other's.
    SELECT @IsUploaded = 0 FROM dbo.Claim WITH (UPDLOCK, HOLDLOCK) WHERE ClaimId = @ClaimId;

    SELECT @FileTypeId = f.FileTypeId, @IsSingle = ft.IsSingle, @IsUploaded = f.IsUploaded, @FileName = f.OriginalFileName
    FROM dbo.ClaimFile f WITH (UPDLOCK, HOLDLOCK)
    JOIN dbo.FileType ft ON ft.FileTypeId = f.FileTypeId
    JOIN dbo.Claim c     ON c.ClaimId = f.ClaimId
    WHERE f.ClaimFileId = @ClaimFileId AND f.ClaimId = @ClaimId AND f.IsDeleted = 0
      AND c.IsDeleted = 0
      AND (@ContractorId IS NULL OR c.ContractorId = @ContractorId)
      AND (@ContractorId IS NOT NULL OR c.StatusId > 1)
      AND (@TeamScopeUserId IS NULL OR c.ContractorId IN
            (SELECT ContractorId FROM dbo.Contractor WHERE AccountManagerUserId = @TeamScopeUserId));

    IF @FileTypeId IS NULL BEGIN ROLLBACK; RETURN 1; END
    IF @IsUploaded = 1     BEGIN COMMIT;   RETURN 0; END   -- idempotent retry

    IF @IsSingle = 1
        UPDATE dbo.ClaimFile
        SET IsDeleted = 1
        WHERE ClaimId = @ClaimId AND FileTypeId = @FileTypeId
          AND IsUploaded = 1 AND IsDeleted = 0 AND ClaimFileId <> @ClaimFileId;

    UPDATE dbo.ClaimFile
    SET IsUploaded = 1, UploadedAt = SYSUTCDATETIME(), SizeBytes = @SizeBytes
    WHERE ClaimFileId = @ClaimFileId;

    INSERT dbo.ClaimEvent (ClaimId, EventType, Message, ActorUserId)
    VALUES (@ClaimId, 'FileUploaded', @FileName, @UserId);

    COMMIT;
    RETURN 0;
END
GO

/* Contractor removes a file before submitting / while answering an info
   request. Soft delete; blob cleanup is a separate job. */
CREATE OR ALTER PROCEDURE dbo.ClaimFileDelete
    @ClaimFileId  INT,
    @ClaimId      INT,
    @ContractorId INT,
    @UserId       INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @StatusId TINYINT, @FileName NVARCHAR(260);

    SELECT @StatusId = c.StatusId, @FileName = f.OriginalFileName
    FROM dbo.ClaimFile f
    JOIN dbo.Claim c ON c.ClaimId = f.ClaimId
    WHERE f.ClaimFileId = @ClaimFileId AND f.ClaimId = @ClaimId AND f.IsDeleted = 0
      AND c.ContractorId = @ContractorId AND c.IsDeleted = 0;

    IF @StatusId IS NULL RETURN 1;
    IF @StatusId NOT IN (1, 4) RETURN 2;

    BEGIN TRAN;
    UPDATE dbo.ClaimFile SET IsDeleted = 1 WHERE ClaimFileId = @ClaimFileId;
    INSERT dbo.ClaimEvent (ClaimId, EventType, Message, ActorUserId)
    VALUES (@ClaimId, 'FileRemoved', @FileName, @UserId);
    COMMIT;

    RETURN 0;
END
GO

/* Blob location for a download SAS. Scoped the same way as ClaimGetById. */
CREATE OR ALTER PROCEDURE dbo.ClaimFileGetById
    @ClaimFileId     INT,
    @ClaimId         INT,
    @ContractorId    INT = NULL,
    @TeamScopeUserId INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT f.ClaimFileId, f.ClaimId, f.FileTypeId, f.OriginalFileName,
           f.BlobContainer, f.BlobName, f.ContentType, f.SizeBytes, f.IsUploaded
    FROM dbo.ClaimFile f
    JOIN dbo.Claim c ON c.ClaimId = f.ClaimId
    WHERE f.ClaimFileId = @ClaimFileId AND f.ClaimId = @ClaimId AND f.IsDeleted = 0
      AND c.IsDeleted = 0
      AND (@ContractorId IS NULL OR c.ContractorId = @ContractorId)
      AND (@ContractorId IS NOT NULL OR c.StatusId > 1)
      AND (@TeamScopeUserId IS NULL OR c.ContractorId IN
            (SELECT ContractorId FROM dbo.Contractor WHERE AccountManagerUserId = @TeamScopeUserId));

    RETURN CASE WHEN @@ROWCOUNT = 0 THEN 1 ELSE 0 END;
END
GO
