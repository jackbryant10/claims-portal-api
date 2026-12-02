using System.ComponentModel.DataAnnotations;

namespace RoofingCRM.DTO.Requests.Claims
{
    /// <summary>A web link to attach to a claim, e.g. a shared PDF or photo album.</summary>
    public class ClaimLinkRequestDTO : IValidatableObject
    {
        [Required(ErrorMessage = ValidationMessages.Required)]
        [MaxLength(2000, ErrorMessage = ValidationMessages.MaxLength)]
        public string Url { get; set; } = "";

        /// <summary>Optional, shown instead of the address, e.g. "Eagle report".</summary>
        [MaxLength(200, ErrorMessage = ValidationMessages.MaxLength)]
        public string? Label { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (!IsWebAddress(Url))
                yield return new ValidationResult("Enter a full web address starting with https:// or http://.", ["url"]);
        }

        /// <summary>
        /// Absolute http(s) only: the address is shown as a clickable link to the team, so schemes such as
        /// javascript: or file: are refused.
        /// </summary>
        public static bool IsWebAddress(string? s) =>
            Uri.TryCreate(s?.Trim(), UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            && !string.IsNullOrEmpty(uri.Host);
    }
}
