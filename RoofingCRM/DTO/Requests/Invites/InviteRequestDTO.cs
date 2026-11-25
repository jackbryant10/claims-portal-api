using RoofingCRM.Auth;
using System.ComponentModel.DataAnnotations;

namespace RoofingCRM.DTO.Requests.Invites
{
    /// <summary>Role is Contractor (needs ContractorId), Reviewer or Admin.</summary>
    public class InviteRequestDTO : IValidatableObject
    {
        [Required(ErrorMessage = ValidationMessages.Required)]
        [MaxLength(256, ErrorMessage = ValidationMessages.MaxLength)]
        public string Email { get; set; } = "";

        [MaxLength(200, ErrorMessage = ValidationMessages.MaxLength)]
        public string? Name { get; set; }

        public string Role { get; set; } = "";

        public int? ContractorId { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (!IsEmail(Email))
            {
                yield return new ValidationResult("Not a valid email address.", ["email"]);
            }

            if (!Roles.IsValid(Role))
            {
                yield return new ValidationResult($"Must be {Roles.Contractor}, {Roles.Reviewer} or {Roles.Admin}.", ["role"]);
            }

            if (Role == Roles.Contractor && ContractorId is null)
            {
                yield return new ValidationResult("Required for contractor users.", ["contractorId"]);
            }
        }

        private static bool IsEmail(string s) =>
            System.Net.Mail.MailAddress.TryCreate(s.Trim(), out var a) && a.Address == s.Trim();
    }
}
