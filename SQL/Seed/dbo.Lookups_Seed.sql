/* Lookup values. Idempotent (MERGE). The ids are referenced by procs and by
   constants in the API, so never renumber them; add new rows at the end. */
SET NOCOUNT ON;

MERGE dbo.ClaimStatus AS t
USING (VALUES
    (1, 'Draft',         N'Draft',          1),
    (2, 'Submitted',     N'New',            2),
    (3, 'InReview',      N'In review',      3),
    (4, 'InfoRequested', N'Info requested', 4),
    (5, 'FindingsSent',  N'Findings sent',  5)
) AS s (StatusId, Code, Name, SortOrder)
ON t.StatusId = s.StatusId
WHEN MATCHED THEN UPDATE SET Code = s.Code, Name = s.Name, SortOrder = s.SortOrder
WHEN NOT MATCHED THEN INSERT (StatusId, Code, Name, SortOrder) VALUES (s.StatusId, s.Code, s.Name, s.SortOrder);

MERGE dbo.FileType AS t
USING (VALUES
    (1, 'EagleReport',       N'Eagle report',       1),
    (2, 'InsuranceEstimate', N'Insurance estimate', 1),
    (3, 'Photo',             N'Photo',              0),
    (4, 'Supporting',        N'Supporting document', 0)
) AS s (FileTypeId, Code, Name, IsSingle)
ON t.FileTypeId = s.FileTypeId
WHEN MATCHED THEN UPDATE SET Code = s.Code, Name = s.Name, IsSingle = s.IsSingle
WHEN NOT MATCHED THEN INSERT (FileTypeId, Code, Name, IsSingle) VALUES (s.FileTypeId, s.Code, s.Name, s.IsSingle);
GO
