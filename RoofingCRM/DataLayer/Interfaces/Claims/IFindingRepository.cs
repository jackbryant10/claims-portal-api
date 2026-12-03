using RoofingCRM.DataLayer.Entities.Claims;

namespace RoofingCRM.DataLayer.Interfaces.Claims
{
    /// <summary>
    /// Team-only. The procs refuse changes once the claim is FindingsSent (InvalidState), and answer
    /// NotFound for a claim outside the caller's <see cref="AccessScope"/>.
    /// </summary>
    public interface IFindingRepository
    {
        /// <param name="source">"Manual" for findings entered in the app.</param>
        Task<(ProcResult Result, int FindingId)> CreateAsync(int claimId, int userId, FindingFields fields, string source,
            AccessScope scope, CancellationToken token);

        /// <param name="sortOrder">Null keeps the current position.</param>
        Task<ProcResult> UpdateAsync(int findingId, int claimId, int userId, FindingFields fields, int? sortOrder,
            AccessScope scope, CancellationToken token);

        Task<ProcResult> DeleteAsync(int findingId, int claimId, int userId, AccessScope scope, CancellationToken token);
    }
}
