using RoofingCRM.Auth;
using System.ComponentModel.DataAnnotations;

namespace RoofingCRM.DTO.Requests.Invites
{
    /// <summary>
    /// Invite someone to sign up. Role defaults to Contractor, which needs exactly one of
    /// <see cref="ContractorId"/> (join an existing company) or <see cref="CompanyName"/> (create one).
    /// Reviewer/Admin invites are admin only and take neither.
    /// </summary>
    public class InviteRequestDTO : IValidatableObject
    {
        [Required(ErrorMessage = ValidationMessages.Required)]
        [MaxLength(256, ErrorMessage = ValidationMessages.MaxLength)]
        public string Email { get; set; } = "";

        [MaxLength(200, ErrorMessage = ValidationMessages.MaxLength)]
        public string? Name { get; set; }

        public string Role { get; set; } = Roles.Contractor;

        public int? ContractorId { get; set; }

        [MaxLength(200, ErrorMessage = ValidationMessages.MaxLength)]
        public string? CompanyName { get; set; }

        /// <summary>
        /// New company only: who manages it. Admins may pick any active team member (default: themselves);
        /// a reviewer's new company is always theirs.
        /// </summary>
        public int? AccountManagerUserId { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (!IsEmail(Email))
                yield return new ValidationResult("Not a valid email address.", ["email"]);

            if (!Roles.IsValid(Role))
                yield return new ValidationResult($"Must be {Roles.Contractor}, {Roles.Reviewer} or {Roles.Admin}.", ["role"]);

            var hasCompany = ContractorId is not null;
            var hasCompanyName = !string.IsNullOrWhiteSpace(CompanyName);

            if (Role == Roles.Contractor && hasCompany == hasCompanyName)
                yield return new ValidationResult("Give either an existing company or a new company name.", ["contractorId"]);

            if (Role != Roles.Contractor && (hasCompany || hasCompanyName))
                yield return new ValidationResult("Only contractor invites belong to a company.", ["contractorId"]);

            // Team members are picked by name (e.g. "Managed by"), and Auth0 sign-up doesn't ask for one.
            if (Role != Roles.Contractor && string.IsNullOrWhiteSpace(Name))
                yield return new ValidationResult("Enter their name: it's how the team will see them in the app.", ["name"]);

            if (AccountManagerUserId is not null && !hasCompanyName)
                yield return new ValidationResult("Only used when creating a new company.", ["accountManagerUserId"]);
        }

        private static bool IsEmail(string s) =>
            System.Net.Mail.MailAddress.TryCreate(s.Trim(), out var a) && a.Address == s.Trim();
    }

    /// <summary>The token from an invite link (/join?invite=...).</summary>
    public class InviteTokenRequestDTO
    {
        [Required(ErrorMessage = ValidationMessages.Required)]
        [MaxLength(100, ErrorMessage = ValidationMessages.MaxLength)]
        public string Token { get; set; } = "";
    }
}
