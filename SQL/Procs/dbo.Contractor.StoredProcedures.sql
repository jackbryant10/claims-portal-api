SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* Admin only (enforced by the API policy). */
CREATE OR ALTER PROCEDURE dbo.ContractorCreate
    @Name         NVARCHAR(200),
    @Email        NVARCHAR(256) = NULL,
    @Phone        VARCHAR(30) = NULL,
    @ContractorId INT = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT ON;

    SET @Name = LTRIM(RTRIM(@Name));
    IF LEN(@Name) = 0 RETURN 3;

    INSERT dbo.Contractor (Name, Email, Phone) VALUES (@Name, @Email, @Phone);
    SET @ContractorId = SCOPE_IDENTITY();
    RETURN 0;
END
GO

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

CREATE OR ALTER PROCEDURE dbo.ContractorGetAll
    @IncludeInactive BIT = 0
AS
BEGIN
    SET NOCOUNT ON;

    SELECT c.ContractorId, c.Name, c.Email, c.Phone, c.IsActive, c.CreatedAt,
           (SELECT COUNT(*) FROM dbo.AppUser u WHERE u.ContractorId = c.ContractorId AND u.IsActive = 1) AS UserCount,
           (SELECT COUNT(*) FROM dbo.Claim  cl WHERE cl.ContractorId = c.ContractorId AND cl.IsDeleted = 0) AS ClaimCount
    FROM dbo.Contractor c
    WHERE @IncludeInactive = 1 OR c.IsActive = 1
    ORDER BY c.Name;
END
GO

CREATE OR ALTER PROCEDURE dbo.ContractorGetById
    @ContractorId INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT c.ContractorId, c.Name, c.Email, c.Phone, c.IsActive, c.CreatedAt,
           (SELECT COUNT(*) FROM dbo.AppUser u WHERE u.ContractorId = c.ContractorId AND u.IsActive = 1) AS UserCount,
           (SELECT COUNT(*) FROM dbo.Claim  cl WHERE cl.ContractorId = c.ContractorId AND cl.IsDeleted = 0) AS ClaimCount
    FROM dbo.Contractor c
    WHERE c.ContractorId = @ContractorId;

    RETURN CASE WHEN @@ROWCOUNT = 0 THEN 1 ELSE 0 END;
END
GO
