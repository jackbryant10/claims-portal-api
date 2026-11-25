namespace RoofingCRM.DataLayer.Entities.Users
{
    /// <summary>A reviewer or admin (dbo.AppUserGetTeam).</summary>
    public class TeamUser
    {
        public int UserId { get; set; }
        public string? Email { get; set; }
        public string? DisplayName { get; set; }
        public string Role { get; set; } = "";
    }
}
