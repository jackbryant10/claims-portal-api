namespace RoofingCRM.DataLayer.Entities.Invites
{
    /// <summary>An open sign-up invite (dbo.Invitation). The token itself is never stored or returned.</summary>
    public class Invitation
    {
        public int InvitationId { get; set; }
        public string Email { get; set; } = "";
        public string? Name { get; set; }
        public string Role { get; set; } = "";
        public int? ContractorId { get; set; }
        public string? ContractorName { get; set; }
        public string? InvitedByName { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime ExpiresAt { get; set; }
        public bool IsExpired { get; set; }
    }

    /// <summary>What dbo.InvitationCreate needs. Either ContractorId or CompanyName for a contractor invite.</summary>
    public sealed record NewInvitation(
        string Email,
        string? Name,
        string Role,
        int? ContractorId,
        string? CompanyName,
        int? AccountManagerUserId,
        int InvitedByUserId,
        byte[] TokenHash,
        DateTime ExpiresAt);
}
