namespace RoofingCRM.DTO.Responses.Users
{
    /// <summary>The signed-in user as the API sees them.</summary>
    public class MeResponseDTO
    {
        public int UserId { get; set; }
        public string? Email { get; set; }
        public string? DisplayName { get; set; }
        public string Role { get; set; } = "";
        public int? ContractorId { get; set; }
    }
}
