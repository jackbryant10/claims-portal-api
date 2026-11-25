namespace RoofingCRM.DataLayer.Entities.Claims
{
    /// <summary>A file as listed on the claim detail (second result set of dbo.ClaimGetById).</summary>
    public class ClaimFileItem
    {
        public int ClaimFileId { get; set; }
        public byte FileTypeId { get; set; }
        public string FileTypeCode { get; set; } = "";
        public string OriginalFileName { get; set; } = "";
        public string ContentType { get; set; } = "";
        public long? SizeBytes { get; set; }
        public DateTime? UploadedAt { get; set; }
        public string? UploadedByName { get; set; }
    }
}
