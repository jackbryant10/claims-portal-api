namespace RoofingCRM.DTO.Responses.Invites
{
    /// <summary>An open invite, as the team sees it.</summary>
    public class InviteResponseDTO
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

        /// <summary>Expired invites stay listed so they can be resent.</summary>
        public bool IsExpired { get; set; }

        /// <summary>
        /// Create and resend only: the sign-up link, so the team member can also send it themselves
        /// (text message, or when the email did not go out). Never returned by the list.
        /// </summary>
        public string? InviteUrl { get; set; }

        /// <summary>Create and resend only: whether the invite email was handed to the mail server.</summary>
        public bool? EmailSent { get; set; }
    }

    /// <summary>What the join page shows before sign-up. Anonymous: the token in the link is the credential.</summary>
    public class InviteLookupResponseDTO
    {
        public string Email { get; set; } = "";
        public string? Name { get; set; }
        public string Role { get; set; } = "";
        public string? CompanyName { get; set; }
        public string? InvitedByName { get; set; }
        public DateTime ExpiresAt { get; set; }
    }

    /// <summary>
    /// Redeem result. The caller's current access token does not carry these yet: the web app must get
    /// a fresh token (the post-login Action adds the claims) before calling anything else.
    /// </summary>
    public class RedeemInviteResponseDTO
    {
        public string Role { get; set; } = "";
        public int? ContractorId { get; set; }
    }
}
