namespace RoofingCRM.DTO.Responses.Contractors
{
    public class ContractorResponseDTO
    {
        public int ContractorId { get; set; }
        public string Name { get; set; } = "";
        public string? Email { get; set; }
        public string? Phone { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
        public int UserCount { get; set; }
        public int ClaimCount { get; set; }
    }
}
