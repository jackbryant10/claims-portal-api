using System.ComponentModel.DataAnnotations;

namespace RoofingCRM.DTO.Requests.Contractors
{
    public class ContractorRequestDTO
    {
        [Required(ErrorMessage = ValidationMessages.Required)]
        [MaxLength(200, ErrorMessage = ValidationMessages.MaxLength)]
        public string Name { get; set; } = "";

        [MaxLength(256, ErrorMessage = ValidationMessages.MaxLength)]
        public string? Email { get; set; }

        [MaxLength(30, ErrorMessage = ValidationMessages.MaxLength)]
        public string? Phone { get; set; }

        /// <summary>Update only.</summary>
        public bool IsActive { get; set; } = true;

        /// <summary>
        /// Create only: the team member (Reviewer or Admin) who will manage the company. Omit to leave
        /// it unassigned. To change it later use PUT /api/contractors/{id}/account-manager.
        /// </summary>
        public int? AccountManagerUserId { get; set; }
    }

    /// <summary>Null leaves the company unassigned (visible to admins only).</summary>
    public class SetAccountManagerRequestDTO
    {
        public int? AccountManagerUserId { get; set; }
    }
}
