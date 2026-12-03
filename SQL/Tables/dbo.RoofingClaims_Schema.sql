/* ============================================================
   Roofing Claims - core schema
   Target DB: RoofingClaims (connection string "SqlServer")

   WHAT THE APP DOES
   -----------------
   Contractors upload an insurance claim (Eagle measurement report, carrier
   estimate, photos). Our review team looks for missing or underpriced items
   and sends findings back.

   IDENTITY / TENANCY
   ------------------
   Auth0 authenticates. A contractor COMPANY (dbo.Contractor) has many users,
   and every user at that company sees all of the company's claims. Role and
   ContractorId live in Auth0 app_metadata and arrive as custom claims
   (<namespace>/role, <namespace>/contractorId, where <namespace> is the
   Auth0:ClaimNamespace setting, e.g. https://your-domain.com). The API authorizes
   from those claims and calls AppUserUpsert on each request/login so dbo.AppUser
   mirrors them for joins and attribution (who submitted, who reviewed).

   SCOPING - READ THIS BEFORE ADDING A PROC
   ----------------------------------------
   Every proc a contractor can reach takes @ContractorId (from the token, never
   from the request body) and filters on it. Team procs take @ContractorId = NULL.
   Contractors never see Draft claims of other companies, never see findings
   until the claim is FindingsSent, and never see ClaimEvent rows with
   IsInternal = 1.

   Every proc the team can reach also takes @TeamScopeUserId, with NO default
   so a caller cannot forget it. A Reviewer passes their own UserId and sees
   only the companies they manage (Contractor.AccountManagerUserId); anything
   else answers 1 NotFound, exactly like another company's claim does for a
   contractor. Admins (and contractors, who are scoped by @ContractorId) pass
   NULL. Unassigned companies are therefore visible to admins only.

   STATUS FLOW (dbo.ClaimStatus)
   -----------------------------
     1 Draft         contractor is still uploading files; invisible to the team
     2 Submitted     ready for review ("New" in the UI); team notified by email
     3 InReview      a reviewer added a finding or picked it up
     4 InfoRequested team asked the contractor for more information/files
     5 FindingsSent  findings are final and visible to the contractor
   Transitions happen only in procs, each guarded by WHERE StatusId IN (...),
   so two reviewers cannot both send findings.

   PROC RETURN CODES (read via a ReturnValue parameter)
   ----------------------------------------------------
     0 OK, 1 NotFound (or not yours), 2 InvalidState, 3 ValidationFailed

   FILES
   -----
   Bytes live in Azure Blob Storage (Azurite locally). dbo.ClaimFile stores the
   blob location only. The API creates the row (IsUploaded = 0), hands the
   browser a short-lived SAS URL, and ClaimFileMarkUploaded flips IsUploaded
   once the upload is confirmed. One active Eagle report and one active estimate
   per claim; uploading a new one replaces (soft-deletes) the old one.

   This file is idempotent: it creates what is missing and drops nothing.
   All times are UTC.
   ============================================================ */

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- ============ Lookups ============
IF OBJECT_ID('dbo.ClaimStatus', 'U') IS NULL
CREATE TABLE dbo.ClaimStatus
(
    StatusId  TINYINT      NOT NULL CONSTRAINT PK_ClaimStatus PRIMARY KEY,
    Code      VARCHAR(20)  NOT NULL CONSTRAINT UX_ClaimStatus_Code UNIQUE,
    Name      NVARCHAR(50) NOT NULL,      -- label shown to the team
    SortOrder TINYINT      NOT NULL
);
GO

IF OBJECT_ID('dbo.FileType', 'U') IS NULL
CREATE TABLE dbo.FileType
(
    FileTypeId TINYINT      NOT NULL CONSTRAINT PK_FileType PRIMARY KEY,
    Code       VARCHAR(30)  NOT NULL CONSTRAINT UX_FileType_Code UNIQUE,
    Name       NVARCHAR(50) NOT NULL,
    IsSingle   BIT          NOT NULL      -- 1 = only one active file of this type per claim
);
GO

-- ============ Contractor (company) ============
IF OBJECT_ID('dbo.Contractor', 'U') IS NULL
CREATE TABLE dbo.Contractor
(
    ContractorId  INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Contractor PRIMARY KEY,
    Name          NVARCHAR(200) NOT NULL,
    Email         NVARCHAR(256) NULL,     -- company contact for notifications
    Phone         VARCHAR(30)   NULL,
    IsActive      BIT NOT NULL CONSTRAINT DF_Contractor_IsActive DEFAULT (1),
    CreatedAt     DATETIME2(3) NOT NULL CONSTRAINT DF_Contractor_CreatedAt DEFAULT SYSUTCDATETIME(),
    LastUpdatedAt DATETIME2(3) NOT NULL CONSTRAINT DF_Contractor_LastUpdatedAt DEFAULT SYSUTCDATETIME()
);
GO

-- ============ AppUser (local mirror of the Auth0 user) ============
IF OBJECT_ID('dbo.AppUser', 'U') IS NULL
CREATE TABLE dbo.AppUser
(
    UserId        INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_AppUser PRIMARY KEY,
    AuthId        VARCHAR(100)  NOT NULL CONSTRAINT UX_AppUser_AuthId UNIQUE,  -- Auth0 "sub"
    Email         NVARCHAR(256) NULL,
    DisplayName   NVARCHAR(200) NULL,
    Role          VARCHAR(20)   NOT NULL,
    ContractorId  INT NULL,
    IsActive      BIT NOT NULL CONSTRAINT DF_AppUser_IsActive DEFAULT (1),
    CreatedAt     DATETIME2(3) NOT NULL CONSTRAINT DF_AppUser_CreatedAt DEFAULT SYSUTCDATETIME(),
    LastSeenAt    DATETIME2(3) NOT NULL CONSTRAINT DF_AppUser_LastSeenAt DEFAULT SYSUTCDATETIME(),

    CONSTRAINT FK_AppUser_Contractor FOREIGN KEY (ContractorId) REFERENCES dbo.Contractor(ContractorId),
    CONSTRAINT CK_AppUser_Role CHECK (Role IN ('Contractor', 'Reviewer', 'Admin')),
    -- contractor users must belong to a company; team users must not
    CONSTRAINT CK_AppUser_ContractorScope CHECK (
        (Role = 'Contractor' AND ContractorId IS NOT NULL) OR
        (Role <> 'Contractor' AND ContractorId IS NULL))
);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_AppUser_Contractor')
CREATE INDEX IX_AppUser_Contractor ON dbo.AppUser(ContractorId) WHERE ContractorId IS NOT NULL;
GO

-- ============ Contractor -> account manager ============
/*
 The team member (Reviewer or Admin) who looks after a contractor company. See
 SCOPING above. Added here rather than in CREATE TABLE dbo.Contractor because it
 references dbo.AppUser, and so existing databases pick it up on re-run.
 ContractorCreate / ContractorSetAccountManager check the user is an active team
 member; a CHECK constraint cannot look at another table.
*/
IF COL_LENGTH('dbo.Contractor', 'AccountManagerUserId') IS NULL
    ALTER TABLE dbo.Contractor ADD AccountManagerUserId INT NULL;
GO

IF OBJECT_ID('dbo.FK_Contractor_AccountManager', 'F') IS NULL
    ALTER TABLE dbo.Contractor ADD CONSTRAINT FK_Contractor_AccountManager
        FOREIGN KEY (AccountManagerUserId) REFERENCES dbo.AppUser(UserId);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Contractor_AccountManager')
CREATE INDEX IX_Contractor_AccountManager ON dbo.Contractor(AccountManagerUserId)
WHERE AccountManagerUserId IS NOT NULL;
GO

-- ============ Claim ============
/*
 ClaimNumber is the CARRIER's claim number, not ours (ours is ClaimId). It is
 not unique: the same carrier claim can come back as a supplement.
 PropertyAddress and InsuranceCarrier are not in the first UI mock but every
 real claim has them, so they are here as nullable columns.
 The savings total is not stored; procs compute SUM(Finding.Amount).
*/
IF OBJECT_ID('dbo.Claim', 'U') IS NULL
CREATE TABLE dbo.Claim
(
    ClaimId              INT IDENTITY(1000,1) NOT NULL CONSTRAINT PK_Claim PRIMARY KEY,
    ContractorId         INT NOT NULL,
    SubmittedByUserId    INT NOT NULL,            -- the user who created it

    HomeownerName        NVARCHAR(200) NOT NULL,
    ClaimNumber          NVARCHAR(50)  NOT NULL,
    InsuranceCarrier     NVARCHAR(150) NULL,
    PropertyAddress      NVARCHAR(300) NULL,

    StatusId             TINYINT NOT NULL CONSTRAINT DF_Claim_StatusId DEFAULT (1),
    AssignedToUserId     INT NULL,                -- reviewer

    SubmittedAt          DATETIME2(3) NULL,       -- first time it left Draft
    FindingsSentAt       DATETIME2(3) NULL,
    FindingsSentByUserId INT NULL,

    CreatedAt            DATETIME2(3) NOT NULL CONSTRAINT DF_Claim_CreatedAt DEFAULT SYSUTCDATETIME(),
    LastUpdatedAt        DATETIME2(3) NOT NULL CONSTRAINT DF_Claim_LastUpdatedAt DEFAULT SYSUTCDATETIME(),
    IsDeleted            BIT NOT NULL CONSTRAINT DF_Claim_IsDeleted DEFAULT (0),

    CONSTRAINT FK_Claim_Contractor  FOREIGN KEY (ContractorId)         REFERENCES dbo.Contractor(ContractorId),
    CONSTRAINT FK_Claim_SubmittedBy FOREIGN KEY (SubmittedByUserId)    REFERENCES dbo.AppUser(UserId),
    CONSTRAINT FK_Claim_AssignedTo  FOREIGN KEY (AssignedToUserId)     REFERENCES dbo.AppUser(UserId),
    CONSTRAINT FK_Claim_SentBy      FOREIGN KEY (FindingsSentByUserId) REFERENCES dbo.AppUser(UserId),
    CONSTRAINT FK_Claim_Status      FOREIGN KEY (StatusId)             REFERENCES dbo.ClaimStatus(StatusId)
);
GO

-- contractor sidebar: "My claims", newest first
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Claim_Contractor')
CREATE INDEX IX_Claim_Contractor ON dbo.Claim(ContractorId, CreatedAt DESC)
INCLUDE (StatusId, HomeownerName, ClaimNumber)
WHERE IsDeleted = 0;
GO

-- team queue: by status, oldest submitted first
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Claim_TeamQueue')
CREATE INDEX IX_Claim_TeamQueue ON dbo.Claim(StatusId, SubmittedAt)
INCLUDE (ContractorId, HomeownerName, ClaimNumber, AssignedToUserId)
WHERE IsDeleted = 0 AND StatusId > 1;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Claim_ClaimNumber')
CREATE INDEX IX_Claim_ClaimNumber ON dbo.Claim(ClaimNumber) WHERE IsDeleted = 0;
GO

-- ============ ClaimFile ============
IF OBJECT_ID('dbo.ClaimFile', 'U') IS NULL
CREATE TABLE dbo.ClaimFile
(
    ClaimFileId      INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ClaimFile PRIMARY KEY,
    ClaimId          INT NOT NULL,
    FileTypeId       TINYINT NOT NULL,

    OriginalFileName NVARCHAR(260)  NOT NULL,   -- shown in the UI; never used as a blob path
    BlobContainer    VARCHAR(63)    NOT NULL,
    BlobName         NVARCHAR(400)  NOT NULL,   -- e.g. claims/{ClaimId}/{guid}.pdf
    ContentType      VARCHAR(100)   NOT NULL,
    SizeBytes        BIGINT NULL,               -- known once uploaded

    IsUploaded       BIT NOT NULL CONSTRAINT DF_ClaimFile_IsUploaded DEFAULT (0),
    UploadedAt       DATETIME2(3) NULL,
    UploadedByUserId INT NOT NULL,

    CreatedAt        DATETIME2(3) NOT NULL CONSTRAINT DF_ClaimFile_CreatedAt DEFAULT SYSUTCDATETIME(),
    IsDeleted        BIT NOT NULL CONSTRAINT DF_ClaimFile_IsDeleted DEFAULT (0),

    CONSTRAINT FK_ClaimFile_Claim      FOREIGN KEY (ClaimId)          REFERENCES dbo.Claim(ClaimId),
    CONSTRAINT FK_ClaimFile_FileType   FOREIGN KEY (FileTypeId)       REFERENCES dbo.FileType(FileTypeId),
    CONSTRAINT FK_ClaimFile_UploadedBy FOREIGN KEY (UploadedByUserId) REFERENCES dbo.AppUser(UserId),
    CONSTRAINT UX_ClaimFile_Blob UNIQUE (BlobContainer, BlobName)
);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_ClaimFile_Claim')
CREATE INDEX IX_ClaimFile_Claim ON dbo.ClaimFile(ClaimId, FileTypeId)
INCLUDE (OriginalFileName, BlobContainer, BlobName, ContentType, SizeBytes, IsUploaded, UploadedAt)
WHERE IsDeleted = 0;
GO

-- one active Eagle report (1) and one active estimate (2) per claim.
-- Literal ids because a filtered index cannot reference FileType.IsSingle.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_ClaimFile_SingleType')
CREATE UNIQUE INDEX UX_ClaimFile_SingleType ON dbo.ClaimFile(ClaimId, FileTypeId)
WHERE IsDeleted = 0 AND IsUploaded = 1 AND FileTypeId IN (1, 2);
GO

-- ============ ClaimLink ============
/*
 A web link the contractor attaches as well as files: a PDF, folder or photo
 album hosted elsewhere (Google Drive, Dropbox, EagleView, ...). We store the
 address only and never fetch it. The API accepts http/https only.
 Links are supporting material: they don't count toward ClaimSubmit's
 required files. Contractors change them while the claim is Draft or
 InfoRequested, like files.
*/
IF OBJECT_ID('dbo.ClaimLink', 'U') IS NULL
CREATE TABLE dbo.ClaimLink
(
    ClaimLinkId   INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ClaimLink PRIMARY KEY,
    ClaimId       INT NOT NULL,
    Url           NVARCHAR(2000) NOT NULL,
    Label         NVARCHAR(200)  NULL,      -- e.g. "Eagle report", "Drone photos"
    AddedByUserId INT NOT NULL,
    CreatedAt     DATETIME2(3) NOT NULL CONSTRAINT DF_ClaimLink_CreatedAt DEFAULT SYSUTCDATETIME(),
    IsDeleted     BIT NOT NULL CONSTRAINT DF_ClaimLink_IsDeleted DEFAULT (0),

    CONSTRAINT FK_ClaimLink_Claim   FOREIGN KEY (ClaimId)       REFERENCES dbo.Claim(ClaimId),
    CONSTRAINT FK_ClaimLink_AddedBy FOREIGN KEY (AddedByUserId) REFERENCES dbo.AppUser(UserId)
);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_ClaimLink_Claim')
CREATE INDEX IX_ClaimLink_Claim ON dbo.ClaimLink(ClaimId, CreatedAt)
INCLUDE (Url, Label, AddedByUserId)
WHERE IsDeleted = 0;
GO

-- ============ Finding ============
/*
 One line of the savings review. Description and Amount are what the mock
 shows. Amount NULL = "Pricing pending". The structured columns (ItemType,
 quantities, unit price, priority, evidence) are optional for manual entry and
 match the shape the AI analysis will produce later, so adding AI needs no
 migration. AdditionalValue convention when priced from quantities:
 (CorrectedQty - ExistingQty) * UnitPrice - the API computes it, not SQL,
 because a reviewer may override it.
*/
IF OBJECT_ID('dbo.Finding', 'U') IS NULL
CREATE TABLE dbo.Finding
(
    FindingId       INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Finding PRIMARY KEY,
    ClaimId         INT NOT NULL,

    Description     NVARCHAR(1000) NOT NULL,
    Amount          DECIMAL(12,2)  NULL,

    ItemType        VARCHAR(20)    NULL,
    ExistingQty     DECIMAL(12,2)  NULL,
    CorrectedQty    DECIMAL(12,2)  NULL,
    Unit            NVARCHAR(20)   NULL,     -- SQ, LF, EA ...
    UnitPrice       DECIMAL(12,2)  NULL,
    Priority        TINYINT        NULL,
    Evidence        NVARCHAR(2000) NULL,
    VerifyNote      NVARCHAR(1000) NULL,

    Source          VARCHAR(10) NOT NULL CONSTRAINT DF_Finding_Source DEFAULT ('Manual'),
    SortOrder       INT NOT NULL CONSTRAINT DF_Finding_SortOrder DEFAULT (0),

    CreatedByUserId INT NOT NULL,
    CreatedAt       DATETIME2(3) NOT NULL CONSTRAINT DF_Finding_CreatedAt DEFAULT SYSUTCDATETIME(),
    UpdatedByUserId INT NULL,
    UpdatedAt       DATETIME2(3) NULL,
    IsDeleted       BIT NOT NULL CONSTRAINT DF_Finding_IsDeleted DEFAULT (0),

    CONSTRAINT FK_Finding_Claim     FOREIGN KEY (ClaimId)         REFERENCES dbo.Claim(ClaimId),
    CONSTRAINT FK_Finding_CreatedBy FOREIGN KEY (CreatedByUserId) REFERENCES dbo.AppUser(UserId),
    CONSTRAINT FK_Finding_UpdatedBy FOREIGN KEY (UpdatedByUserId) REFERENCES dbo.AppUser(UserId),
    CONSTRAINT CK_Finding_Amount    CHECK (Amount IS NULL OR Amount >= 0),
    CONSTRAINT CK_Finding_ItemType  CHECK (ItemType IS NULL OR ItemType IN ('missing', 'underpriced', 'quantity', 'classification')),
    CONSTRAINT CK_Finding_Priority  CHECK (Priority IS NULL OR Priority BETWEEN 1 AND 3),
    CONSTRAINT CK_Finding_Source    CHECK (Source IN ('Manual', 'AI'))
);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Finding_Claim')
CREATE INDEX IX_Finding_Claim ON dbo.Finding(ClaimId, SortOrder, FindingId)
INCLUDE (Description, Amount)
WHERE IsDeleted = 0;
GO

-- ============ ClaimEvent (audit trail + contractor timeline + info requests) ============
/*
 Append-only. EventType values:
   Created, Submitted, FileUploaded, FileRemoved, LinkAdded, LinkRemoved,
   Assigned, StatusChanged, InfoRequested, InfoProvided, FindingsSent,
   TeamNotified, ContractorNotified
 Message carries free text (the info request, the contractor's reply).
 IsInternal = 1 rows (Assigned, TeamNotified, ...) are never shown to contractors.
*/
IF OBJECT_ID('dbo.ClaimEvent', 'U') IS NULL
CREATE TABLE dbo.ClaimEvent
(
    ClaimEventId BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ClaimEvent PRIMARY KEY,
    ClaimId      INT NOT NULL,
    EventType    VARCHAR(30) NOT NULL,
    FromStatusId TINYINT NULL,
    ToStatusId   TINYINT NULL,
    Message      NVARCHAR(2000) NULL,
    IsInternal   BIT NOT NULL CONSTRAINT DF_ClaimEvent_IsInternal DEFAULT (0),
    ActorUserId  INT NULL,                   -- NULL = system
    CreatedAt    DATETIME2(3) NOT NULL CONSTRAINT DF_ClaimEvent_CreatedAt DEFAULT SYSUTCDATETIME(),

    CONSTRAINT FK_ClaimEvent_Claim FOREIGN KEY (ClaimId)     REFERENCES dbo.Claim(ClaimId),
    CONSTRAINT FK_ClaimEvent_Actor FOREIGN KEY (ActorUserId) REFERENCES dbo.AppUser(UserId),
    CONSTRAINT FK_ClaimEvent_From  FOREIGN KEY (FromStatusId) REFERENCES dbo.ClaimStatus(StatusId),
    CONSTRAINT FK_ClaimEvent_To    FOREIGN KEY (ToStatusId)   REFERENCES dbo.ClaimStatus(StatusId)
);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_ClaimEvent_Claim')
CREATE INDEX IX_ClaimEvent_Claim ON dbo.ClaimEvent(ClaimId, CreatedAt)
INCLUDE (EventType, FromStatusId, ToStatusId, IsInternal, ActorUserId);
GO

-- ============ Invitation (sign-up invites) ============
/*
 A team member invites someone by email; they sign up in Auth0 and the API then
 redeems the invite, writing role/contractorId into their Auth0 app_metadata.
 The raw token only exists in the emailed link: we store its SHA-256.
 Role Contractor needs a ContractorId (the company they join); Reviewer/Admin
 invites (admin only) have none, and only admins can see them.
 Open = RedeemedAt and RevokedAt are NULL. Usable = open and ExpiresAt in the
 future. RedeemedByAuthId is the Auth0 "sub" that used it: dbo.AppUser may not
 have a row for them yet. Email is stored lower-case.
*/
IF OBJECT_ID('dbo.Invitation', 'U') IS NULL
CREATE TABLE dbo.Invitation
(
    InvitationId     INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Invitation PRIMARY KEY,
    TokenHash        BINARY(32)    NOT NULL CONSTRAINT UX_Invitation_TokenHash UNIQUE,
    Email            NVARCHAR(256) NOT NULL,
    Name             NVARCHAR(200) NULL,
    Role             VARCHAR(20)   NOT NULL,
    ContractorId     INT NULL,
    InvitedByUserId  INT NOT NULL,
    CreatedAt        DATETIME2(3)  NOT NULL CONSTRAINT DF_Invitation_CreatedAt DEFAULT SYSUTCDATETIME(),
    ExpiresAt        DATETIME2(3)  NOT NULL,
    RedeemedAt       DATETIME2(3)  NULL,
    RedeemedByAuthId VARCHAR(100)  NULL,
    RevokedAt        DATETIME2(3)  NULL,
    RevokedByUserId  INT NULL,

    CONSTRAINT FK_Invitation_Contractor FOREIGN KEY (ContractorId)    REFERENCES dbo.Contractor(ContractorId),
    CONSTRAINT FK_Invitation_InvitedBy  FOREIGN KEY (InvitedByUserId) REFERENCES dbo.AppUser(UserId),
    CONSTRAINT FK_Invitation_RevokedBy  FOREIGN KEY (RevokedByUserId) REFERENCES dbo.AppUser(UserId),
    CONSTRAINT CK_Invitation_Role CHECK (Role IN ('Contractor', 'Reviewer', 'Admin')),
    CONSTRAINT CK_Invitation_ContractorScope CHECK (
        (Role = 'Contractor' AND ContractorId IS NOT NULL) OR
        (Role <> 'Contractor' AND ContractorId IS NULL))
);
GO

-- open invites by email (one usable invite per address) and by company (team list)
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Invitation_Open')
CREATE INDEX IX_Invitation_Open ON dbo.Invitation(Email)
INCLUDE (ContractorId, ExpiresAt)
WHERE RedeemedAt IS NULL AND RevokedAt IS NULL;
GO
