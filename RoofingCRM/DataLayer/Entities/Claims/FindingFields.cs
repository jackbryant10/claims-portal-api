namespace RoofingCRM.DataLayer.Entities.Claims
{
    /// <summary>The editable fields of a finding, passed to dbo.FindingCreate / dbo.FindingUpdate.</summary>
    public class FindingFields
    {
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
    }
}
