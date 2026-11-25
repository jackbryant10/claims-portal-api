using System.ComponentModel.DataAnnotations;

namespace RoofingCRM.DTO.Requests.Claims
{
    /// <summary>The claim header a contractor enters (create and edit).</summary>
    public class ClaimDetailsRequestDTO
    {
        [Required(ErrorMessage = ValidationMessages.Required)]
        [MaxLength(200, ErrorMessage = ValidationMessages.MaxLength)]
        public string HomeownerName { get; set; } = "";

        [Required(ErrorMessage = ValidationMessages.Required)]
        [MaxLength(50, ErrorMessage = ValidationMessages.MaxLength)]
        public string ClaimNumber { get; set; } = "";

        [MaxLength(150, ErrorMessage = ValidationMessages.MaxLength)]
        public string? InsuranceCarrier { get; set; }

        [MaxLength(300, ErrorMessage = ValidationMessages.MaxLength)]
        public string? PropertyAddress { get; set; }
    }
}
