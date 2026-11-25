namespace RoofingCRM.DTO.Responses.Claims
{
    /// <summary>A row of the review team's incoming queue.</summary>
    public class TeamClaimResponseDTO
    {
        public int ClaimId { get; set; }
        public int ContractorId { get; set; }
        public string ContractorName { get; set; } = "";
        public string HomeownerName { get; set; } = "";
        public string ClaimNumber { get; set; } = "";
        public string? InsuranceCarrier { get; set; }
        public byte StatusId { get; set; }
        public string StatusCode { get; set; } = "";
        public string StatusName { get; set; } = "";
        public int? AssignedToUserId { get; set; }
        public string? AssignedToName { get; set; }
        public DateTime? SubmittedAt { get; set; }
        public DateTime LastUpdatedAt { get; set; }
        public int PhotoCount { get; set; }
        public int FindingCount { get; set; }
        public decimal? TotalSavings { get; set; }
    }
}
