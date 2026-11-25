using System.ComponentModel.DataAnnotations;

namespace RoofingCRM.DTO.Requests.Claims
{
    /// <summary>
    /// One savings-review line. Amount null = "Pricing pending". The structured fields are optional
    /// for manual entry.
    /// </summary>
    public class FindingRequestDTO : IValidatableObject
    {
        public static readonly string[] ItemTypes = ["missing", "underpriced", "quantity", "classification"];

        [Required(ErrorMessage = ValidationMessages.Required)]
        [MaxLength(1000, ErrorMessage = ValidationMessages.MaxLength)]
        public string Description { get; set; } = "";

        [Range(typeof(decimal), "0", ValidationMessages.MaxMoney, ErrorMessage = ValidationMessages.Range,
            ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
        public decimal? Amount { get; set; }

        /// <summary>One of <see cref="ItemTypes"/>, any case.</summary>
        public string? ItemType { get; set; }

        [Range(typeof(decimal), ValidationMessages.MinQty, ValidationMessages.MaxMoney, ErrorMessage = ValidationMessages.Range,
            ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
        public decimal? ExistingQty { get; set; }

        [Range(typeof(decimal), ValidationMessages.MinQty, ValidationMessages.MaxMoney, ErrorMessage = ValidationMessages.Range,
            ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
        public decimal? CorrectedQty { get; set; }

        [MaxLength(20, ErrorMessage = ValidationMessages.MaxLength)]
        public string? Unit { get; set; }

        [Range(typeof(decimal), "0", ValidationMessages.MaxMoney, ErrorMessage = ValidationMessages.Range,
            ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
        public decimal? UnitPrice { get; set; }

        [Range(1, 3, ErrorMessage = ValidationMessages.Range)]
        public byte? Priority { get; set; }

        [MaxLength(2000, ErrorMessage = ValidationMessages.MaxLength)]
        public string? Evidence { get; set; }

        [MaxLength(1000, ErrorMessage = ValidationMessages.MaxLength)]
        public string? VerifyNote { get; set; }

        /// <summary>Update only. Null keeps the current position.</summary>
        public int? SortOrder { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (ItemType is not null && !ItemTypes.Contains(ItemType, StringComparer.OrdinalIgnoreCase))
            {
                yield return new ValidationResult($"Must be one of: {string.Join(", ", ItemTypes)}.", ["itemType"]);
            }
        }
    }
}
