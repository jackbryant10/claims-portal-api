using RoofingCRM.DataLayer.Entities.Claims;

namespace RoofingCRM.DataLayer.Interfaces.Claims
{
    /// <summary>Team-only. The procs refuse changes once the claim is FindingsSent (InvalidState).</summary>
    public interface IFindingRepository
    {
        /// <param name="source">"Manual" for findings entered in the app.</param>
        Task<(ProcResult Result, int FindingId)> CreateAsync(int claimId, int userId, FindingFields fields, string source, CancellationToken token);

        /// <param name="sortOrder">Null keeps the current position.</param>
        Task<ProcResult> UpdateAsync(int findingId, int claimId, int userId, FindingFields fields, int? sortOrder, CancellationToken token);

        Task<ProcResult> DeleteAsync(int findingId, int claimId, int userId, CancellationToken token);
    }
}
