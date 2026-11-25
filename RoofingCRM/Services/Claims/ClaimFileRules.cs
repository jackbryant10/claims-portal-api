using RoofingCRM.DataLayer.Entities.Claims;

namespace RoofingCRM.Services.Claims
{
    /// <summary>Which files a claim accepts. Used by request validation and by the upload service.</summary>
    public static class ClaimFileRules
    {
        private const string Pdf = "application/pdf";

        private static readonly Dictionary<string, string> ExtensionsByContentType = new(StringComparer.OrdinalIgnoreCase)
        {
            [Pdf] = ".pdf",
            ["image/jpeg"] = ".jpg",
            ["image/png"] = ".png",
            ["image/heic"] = ".heic",
            ["image/webp"] = ".webp",
        };

        public static IEnumerable<string> AllowedContentTypes => ExtensionsByContentType.Keys;

        public static bool IsAllowedContentType(string? contentType) =>
            ExtensionsByContentType.ContainsKey(contentType ?? "");

        /// <summary>Eagle reports and estimates must be PDFs; photos and supporting files may be images.</summary>
        public static bool IsContentTypeAllowedForFileType(FileType fileType, string? contentType) =>
            string.Equals(contentType, Pdf, StringComparison.OrdinalIgnoreCase)
            || fileType is FileType.Photo or FileType.Supporting;

        /// <summary>Our own blob name. The user's file name is never used in the blob path.</summary>
        public static string NewBlobName(int claimId, string contentType) =>
            $"claims/{claimId}/{Guid.NewGuid():N}{ExtensionsByContentType[contentType]}";
    }
}
