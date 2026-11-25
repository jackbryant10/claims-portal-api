namespace RoofingCRM.DataLayer.Entities.Claims
{
    /// <summary>dbo.ClaimStatus ids. Never renumbered (see SQL/Seed/dbo.Lookups_Seed.sql).</summary>
    public enum ClaimStatus : byte
    {
        Draft = 1,
        Submitted = 2,
        InReview = 3,
        InfoRequested = 4,
        FindingsSent = 5,
    }

    /// <summary>dbo.FileType ids.</summary>
    public enum FileType : byte
    {
        EagleReport = 1,
        InsuranceEstimate = 2,
        Photo = 3,
        Supporting = 4,
    }
}
