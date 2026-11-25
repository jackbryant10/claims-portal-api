namespace RoofingCRM.DataLayer.Entities.Claims
{
    /// <summary>First result set of dbo.ClaimGetById.</summary>
    public class ClaimHeader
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
}
