using RoofingCRM.DataLayer.Entities.Claims;
using RoofingCRM.DTO.Requests.Claims;

namespace RoofingCRM.Services.Interfaces.Claims
{
    /// <summary>
    /// The claim workflow. Status and ownership rules are enforced by the procs; this layer adds the
    /// user-facing messages and sends the notification emails after a status change commits.
    /// </summary>
    public interface IClaimService
    {
        Task<List<ContractorClaimListItem>> GetListForContractorAsync(int contractorId, CancellationToken token);
        Task<List<TeamClaimListItem>> GetListForTeamAsync(TeamClaimFilter filter, CancellationToken token);

        /// <param name="scopeContractorId">The caller's company for contractors; null for the team.</param>
        Task<ClaimDetail?> GetByIdAsync(int claimId, int? scopeContractorId, CancellationToken token);

        // ----- contractor -----
        Task<ServiceResult<int>> CreateAsync(int contractorId, int userId, ClaimDetailsRequestDTO request, CancellationToken token);
        Task<ServiceResult> UpdateDetailsAsync(int claimId, int contractorId, ClaimDetailsRequestDTO request, CancellationToken token);
        Task<ServiceResult> DeleteDraftAsync(int claimId, int contractorId, CancellationToken token);
        Task<ServiceResult> SubmitAsync(int claimId, int contractorId, int userId, CancellationToken token);
        Task<ServiceResult> ProvideInfoAsync(int claimId, int contractorId, int userId, string? message, CancellationToken token);

        // ----- team -----
        Task<ServiceResult> AssignAsync(int claimId, int? assignedToUserId, int userId, CancellationToken token);
        Task<ServiceResult> RequestInfoAsync(int claimId, int userId, string message, CancellationToken token);
        Task<ServiceResult> SendFindingsAsync(int claimId, int userId, CancellationToken token);
    }
}
