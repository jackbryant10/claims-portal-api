namespace RoofingCRM.DataLayer.Entities.Claims
{
    /// <summary>A row of dbo.ClaimGetListForContractor.</summary>
    public class ContractorClaimListItem
    {
        public int ClaimId { get; set; }
        public string HomeownerName { get; set; } = "";
        public string ClaimNumber { get; set; } = "";
        public string? InsuranceCarrier { get; set; }
        public byte StatusId { get; set; }
        public string StatusCode { get; set; } = "";
        public string StatusName { get; set; } = "";
        public DateTime CreatedAt { get; set; }
        public DateTime? SubmittedAt { get; set; }
        public DateTime? FindingsSentAt { get; set; }
        public DateTime LastUpdatedAt { get; set; }
        public string? SubmittedByName { get; set; }
        public decimal? TotalSavings { get; set; }
    }
}
