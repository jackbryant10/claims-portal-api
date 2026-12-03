using RoofingCRM.DataLayer.Entities.Claims;

namespace RoofingCRM.DataLayer.Interfaces.Claims
{
    /// <summary>
    /// Claim-level procs. Ownership and status rules live in the procs: every call a user can reach
    /// passes the caller's <see cref="AccessScope"/>, and the proc answers NotFound for a claim it may
    /// not see.
    /// </summary>
    public interface IClaimRepository
    {
        Task<List<ContractorClaimListItem>> GetListForContractorAsync(int contractorId, CancellationToken token);

        /// <param name="scope">A team scope; a reviewer sees only the companies they manage.</param>
        Task<List<TeamClaimListItem>> GetListForTeamAsync(TeamClaimFilter filter, AccessScope scope, CancellationToken token);

        /// <returns>Null when the claim does not exist or is not visible to the caller.</returns>
        Task<ClaimDetail?> GetByIdAsync(int claimId, AccessScope scope, CancellationToken token);

        /// <summary>Header only, unrestricted. For background/system use (notifications), never for a user's request.</summary>
        Task<ClaimHeader?> GetHeaderForSystemAsync(int claimId, CancellationToken token);

        // ----- contractor actions -----
        Task<(ProcResult Result, int ClaimId)> CreateAsync(int contractorId, int userId, string homeownerName, string claimNumber,
            string? insuranceCarrier, string? propertyAddress, CancellationToken token);
        Task<ProcResult> UpdateDetailsAsync(int claimId, int contractorId, string homeownerName, string claimNumber,
            string? insuranceCarrier, string? propertyAddress, CancellationToken token);
        Task<ProcResult> SubmitAsync(int claimId, int contractorId, int userId, CancellationToken token);
        Task<ProcResult> ProvideInfoAsync(int claimId, int contractorId, int userId, string? message, CancellationToken token);
        Task<ProcResult> DeleteDraftAsync(int claimId, int contractorId, CancellationToken token);

        // ----- team actions (team scopes only) -----
        Task<ProcResult> AssignAsync(int claimId, int? assignedToUserId, int userId, AccessScope scope, CancellationToken token);
        Task<ProcResult> RequestInfoAsync(int claimId, int userId, string message, AccessScope scope, CancellationToken token);
        Task<ProcResult> SendFindingsAsync(int claimId, int userId, AccessScope scope, CancellationToken token);

        // ----- history -----
        Task<ProcResult> CreateEventAsync(int claimId, string eventType, string? message, bool isInternal, int? actorUserId, CancellationToken token);
    }
}
