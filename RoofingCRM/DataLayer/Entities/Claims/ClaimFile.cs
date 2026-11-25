namespace RoofingCRM.DataLayer.Entities.Claims
{
    /// <summary>One file with its blob location (dbo.ClaimFileGetById). Never returned to clients.</summary>
    public class ClaimFile
    {
        public int ClaimFileId { get; set; }
        public int ClaimId { get; set; }
        public byte FileTypeId { get; set; }
        public string OriginalFileName { get; set; } = "";
        public string BlobContainer { get; set; } = "";
        public string BlobName { get; set; } = "";
        public string ContentType { get; set; } = "";
        public long? SizeBytes { get; set; }
        public bool IsUploaded { get; set; }
    }
}
