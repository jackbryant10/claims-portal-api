namespace RoofingCRM.DataLayer.Entities.Contractors
{
    /// <summary>A contractor company. Users are linked to it in Auth0 app_metadata (contractorId).</summary>
    public class Contractor
    {
        public int ContractorId { get; set; }
        public string Name { get; set; } = "";
        public string? Email { get; set; }
        public string? Phone { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }

        /// <summary>The team member who manages this company. Null = unassigned (admins only).</summary>
        public int? AccountManagerUserId { get; set; }
        public string? AccountManagerName { get; set; }
        public string? AccountManagerEmail { get; set; }

        public int UserCount { get; set; }
        public int ClaimCount { get; set; }
    }
}
