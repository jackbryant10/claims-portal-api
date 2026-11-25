using RoofingCRM.DataLayer.Entities.Claims;
using RoofingCRM.Services.Claims;
using System.ComponentModel.DataAnnotations;

namespace RoofingCRM.DTO.Requests.Claims
{
    /// <summary>Step 1 of an upload: what the browser is about to send.</summary>
    public class StartUploadRequestDTO : IValidatableObject
    {
        /// <summary>1 Eagle report, 2 estimate, 3 photo, 4 supporting.</summary>
        public byte FileTypeId { get; set; }

        [Required(ErrorMessage = ValidationMessages.Required)]
        [MaxLength(260, ErrorMessage = ValidationMessages.MaxLength)]
        public string FileName { get; set; } = "";

        public string? ContentType { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (!Enum.IsDefined((FileType)FileTypeId))
            {
                yield return new ValidationResult("Unknown file type.", ["fileTypeId"]);
            }

            if (!ClaimFileRules.IsAllowedContentType(ContentType))
            {
                yield return new ValidationResult(
                    $"Allowed types: {string.Join(", ", ClaimFileRules.AllowedContentTypes)}.", ["contentType"]);
            }

            if (!ClaimFileRules.IsContentTypeAllowedForFileType((FileType)FileTypeId, ContentType))
            {
                yield return new ValidationResult("Eagle reports and estimates must be PDFs.", ["contentType"]);
            }
        }
    }
}
