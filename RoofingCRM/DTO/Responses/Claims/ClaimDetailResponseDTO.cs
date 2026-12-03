namespace RoofingCRM.DTO.Responses.Claims
{
    /// <summary>The claim page: header, files, findings, history and links.</summary>
    public class ClaimDetailResponseDTO
    {
        public ClaimHeaderResponseDTO Claim { get; set; } = new();
        public List<ClaimFileResponseDTO> Files { get; set; } = [];
        public List<FindingResponseDTO> Findings { get; set; } = [];
        public List<ClaimEventResponseDTO> Events { get; set; } = [];
        public List<ClaimLinkResponseDTO> Links { get; set; } = [];
    }

    public class ClaimLinkResponseDTO
    {
        public int ClaimLinkId { get; set; }
        public string Url { get; set; } = "";
        public string? Label { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? AddedByName { get; set; }
    }

    public class ClaimHeaderResponseDTO
    {
        public int ClaimId { get; set; }
        public int ContractorId { get; set; }
        public string ContractorName { get; set; } = "";
        public string HomeownerName { get; set; } = "";
        public string ClaimNumber { get; set; } = "";
        public string? InsuranceCarrier { get; set; }
        public string? PropertyAddress { get; set; }
        public byte StatusId { get; set; }
        public string StatusCode { get; set; } = "";
        public string StatusName { get; set; } = "";
        public int SubmittedByUserId { get; set; }
        public string? SubmittedByName { get; set; }
        public int? AssignedToUserId { get; set; }
        public string? AssignedToName { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? SubmittedAt { get; set; }
        public DateTime? FindingsSentAt { get; set; }
        public DateTime LastUpdatedAt { get; set; }
        public decimal? TotalSavings { get; set; }
    }

    public class ClaimFileResponseDTO
    {
        public int ClaimFileId { get; set; }
        public byte FileTypeId { get; set; }
        public string FileTypeCode { get; set; } = "";
        public string OriginalFileName { get; set; } = "";
        public string ContentType { get; set; } = "";
        public long? SizeBytes { get; set; }
        public DateTime? UploadedAt { get; set; }
        public string? UploadedByName { get; set; }
    }

    public class FindingResponseDTO
    {
        public int FindingId { get; set; }
        public string Description { get; set; } = "";
        public decimal? Amount { get; set; }
        public string? ItemType { get; set; }
        public decimal? ExistingQty { get; set; }
        public decimal? CorrectedQty { get; set; }
        public string? Unit { get; set; }
        public decimal? UnitPrice { get; set; }
        public byte? Priority { get; set; }
        public string? Evidence { get; set; }
        public string? VerifyNote { get; set; }
        public string Source { get; set; } = "";
        public int SortOrder { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? CreatedByName { get; set; }
    }

    public class ClaimEventResponseDTO
    {
        public long ClaimEventId { get; set; }
        public string EventType { get; set; } = "";
        public byte? FromStatusId { get; set; }
        public byte? ToStatusId { get; set; }
        public string? Message { get; set; }
        public bool IsInternal { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? ActorName { get; set; }
    }
}
