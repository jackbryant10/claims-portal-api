namespace RoofingCRM.DataLayer.Entities.Claims
{
    /// <summary>Everything dbo.ClaimGetById returns, as the caller is allowed to see it.</summary>
    public class ClaimDetail
    {
        public ClaimHeader Claim { get; set; } = new();
        public List<ClaimFileItem> Files { get; set; } = [];
        public List<Finding> Findings { get; set; } = [];
        public List<ClaimEvent> Events { get; set; } = [];
    }
}
