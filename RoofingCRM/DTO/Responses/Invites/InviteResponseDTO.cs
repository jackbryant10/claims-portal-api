namespace RoofingCRM.DTO.Responses.Invites
{
    /// <summary>SentBy: "Auth0" or "App". LinkExpiresAt is only known when the app sent the link.</summary>
    public class InviteResponseDTO
    {
        public string AuthId { get; set; } = "";
        public string Email { get; set; } = "";
        public string SentBy { get; set; } = "";
        public DateTimeOffset? LinkExpiresAt { get; set; }
    }
}
