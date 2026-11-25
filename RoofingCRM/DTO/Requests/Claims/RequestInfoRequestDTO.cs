using System.ComponentModel.DataAnnotations;

namespace RoofingCRM.DTO.Requests.Claims
{
    /// <summary>What the review team needs from the contractor.</summary>
    public class RequestInfoRequestDTO
    {
        [Required(ErrorMessage = ValidationMessages.Required)]
        [MaxLength(2000, ErrorMessage = ValidationMessages.MaxLength)]
        public string? Message { get; set; }
    }
}
