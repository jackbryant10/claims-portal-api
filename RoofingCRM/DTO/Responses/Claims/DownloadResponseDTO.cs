namespace RoofingCRM.DTO.Responses.Claims
{
    /// <summary>A short-lived read URL for one file.</summary>
    public class DownloadResponseDTO
    {
        public Uri Url { get; set; } = null!;
        public DateTimeOffset ExpiresAt { get; set; }
    }
}
