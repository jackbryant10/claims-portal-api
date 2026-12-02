namespace RoofingCRM.DataLayer.Interfaces.Claims
{
    /// <summary>
    /// Web links on a claim (dbo.ClaimLink). Contractor only: the procs check the claim belongs to
    /// <c>contractorId</c> (from the token) and is Draft or InfoRequested. Links are read with the claim
    /// detail (ClaimGetById).
    /// </summary>
    public interface IClaimLinkRepository
    {
        /// <returns>ValidationFailed for an empty address or a claim that already has 50 links.</returns>
        Task<(ProcResult Result, int ClaimLinkId)> CreateAsync(int claimId, int contractorId, int userId, string url, string? label,
            CancellationToken token);

        Task<ProcResult> DeleteAsync(int claimLinkId, int claimId, int contractorId, int userId, CancellationToken token);
    }
}
