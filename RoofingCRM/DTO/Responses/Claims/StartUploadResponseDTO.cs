namespace RoofingCRM.DTO.Responses.Claims
{
    /// <summary>
    /// Step 1 of an upload. The browser PUTs the file to <see cref="UploadUrl"/> with
    /// <see cref="RequiredHeaders"/>, then calls /complete.
    /// </summary>
    public class StartUploadResponseDTO
    {
        public int ClaimFileId { get; set; }
        public Uri UploadUrl { get; set; } = null!;
        public DateTimeOffset ExpiresAt { get; set; }
        public Dictionary<string, string> RequiredHeaders { get; set; } = [];
    }
}
