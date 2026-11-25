namespace RoofingCRM.DataLayer.Entities.Claims
{
    /// <summary>Filters for dbo.ClaimGetListForTeam. Every one is optional.</summary>
    public class TeamClaimFilter
    {
        public byte? StatusId { get; set; }
        public int? AssignedToUserId { get; set; }
        public int? ContractorId { get; set; }
        public string? Search { get; set; }
    }
}
