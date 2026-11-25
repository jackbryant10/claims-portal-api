using System.ComponentModel.DataAnnotations;

namespace RoofingCRM.DTO.Requests.Invites
{
    public class ResendInviteRequestDTO
    {
        [Required(ErrorMessage = ValidationMessages.Required)]
        [MaxLength(256, ErrorMessage = ValidationMessages.MaxLength)]
        public string Email { get; set; } = "";
    }
}
