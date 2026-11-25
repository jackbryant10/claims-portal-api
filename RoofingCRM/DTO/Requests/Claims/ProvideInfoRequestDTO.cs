using System.ComponentModel.DataAnnotations;

namespace RoofingCRM.DTO.Requests.Claims
{
    /// <summary>The contractor's reply to an info request. The message is optional.</summary>
    public class ProvideInfoRequestDTO
    {
        [MaxLength(2000, ErrorMessage = ValidationMessages.MaxLength)]
        public string? Message { get; set; }
    }
}
