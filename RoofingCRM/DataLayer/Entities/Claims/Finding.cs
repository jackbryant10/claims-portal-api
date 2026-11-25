namespace RoofingCRM.DataLayer.Entities.Claims
{
    /// <summary>
    /// One savings-review line (third result set of dbo.ClaimGetById). Amount null means
    /// "Pricing pending".
    /// </summary>
    public class Finding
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
}
