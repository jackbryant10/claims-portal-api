namespace RoofingCRM.DataLayer.Entities.Claims
{
    /// <summary>Everything dbo.ClaimGetById returns, as the caller is allowed to see it.</summary>
    public class ClaimDetail
    {
        public ClaimHeader Claim { get; set; } = new();
        public List<ClaimFileItem> Files { get; set; } = [];
        public List<Finding> Findings { get; set; } = [];
        public List<ClaimEvent> Events { get; set; } = [];
        public List<ClaimLinkItem> Links { get; set; } = [];
    }

    /// <summary>A web link on the claim (fifth result set of dbo.ClaimGetById).</summary>
    public class ClaimLinkItem
    {
        public int ClaimLinkId { get; set; }
        public string Url { get; set; } = "";
        public string? Label { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? AddedByName { get; set; }
    }
}
