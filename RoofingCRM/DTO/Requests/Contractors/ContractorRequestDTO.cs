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
    }
}
