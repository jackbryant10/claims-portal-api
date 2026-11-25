namespace RoofingCRM.DTO.Responses.Users
{
    public class TeamUserResponseDTO
    {
        public int UserId { get; set; }
        public string? Email { get; set; }
        public string? DisplayName { get; set; }
        public string Role { get; set; } = "";
    }
}
