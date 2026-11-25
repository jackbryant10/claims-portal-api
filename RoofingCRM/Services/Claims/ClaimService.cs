using RoofingCRM.DataLayer;
using RoofingCRM.DataLayer.Entities.Claims;
using RoofingCRM.DataLayer.Interfaces.Claims;
using RoofingCRM.DTO.Requests.Claims;
using RoofingCRM.Services.Interfaces.Claims;
using RoofingCRM.Services.Interfaces.Notifications;

namespace RoofingCRM.Services.Claims
{
    public class ClaimService(IClaimRepository claimRepository, INotificationService notificationService) : IClaimService
    {
        private readonly IClaimRepository _claimRepository = claimRepository;
        private readonly INotificationService _notificationService = notificationService;

        public Task<List<ContractorClaimListItem>> GetListForContractorAsync(int contractorId, CancellationToken token) =>
            _claimRepository.GetListForContractorAsync(contractorId, token);

        public Task<List<TeamClaimListItem>> GetListForTeamAsync(TeamClaimFilter filter, AccessScope scope, CancellationToken token) =>
            _claimRepository.GetListForTeamAsync(filter, scope, token);

        public Task<ClaimDetail?> GetByIdAsync(int claimId, AccessScope scope, CancellationToken token) =>
            _claimRepository.GetByIdAsync(claimId, scope, token);

        // ---------- contractor ----------

        public async Task<ServiceResult<int>> CreateAsync(int contractorId, int userId, ClaimDetailsRequestDTO request, CancellationToken token)
        {
            var (result, claimId) = await _claimRepository.CreateAsync(contractorId, userId,
                request.HomeownerName, request.ClaimNumber, request.InsuranceCarrier, request.PropertyAddress, token);

            return result == ProcResult.Ok
                ? ServiceResult<int>.Ok(claimId)
                : ServiceResult<int>.Fail(result, "Homeowner name and claim number are required.");
        }

        public async Task<ServiceResult> UpdateDetailsAsync(int claimId, int contractorId, ClaimDetailsRequestDTO request, CancellationToken token)
        {
            var result = await _claimRepository.UpdateDetailsAsync(claimId, contractorId,
                request.HomeownerName, request.ClaimNumber, request.InsuranceCarrier, request.PropertyAddress, token);

            return ServiceResult.From(result, result == ProcResult.InvalidState
                ? "The claim can only be edited while it is a draft or more information has been requested."
                : null);
        }

        public async Task<ServiceResult> DeleteDraftAsync(int claimId, int contractorId, CancellationToken token)
        {
            var result = await _claimRepository.DeleteDraftAsync(claimId, contractorId, token);

            return ServiceResult.From(result, result == ProcResult.InvalidState ? "Only draft claims can be deleted." : null);
        }

        public async Task<ServiceResult> SubmitAsync(int claimId, int contractorId, int userId, CancellationToken token)
        {
            var result = await _claimRepository.SubmitAsync(claimId, contractorId, userId, token);
            if (result != ProcResult.Ok)
            {
                return ServiceResult.Fail(result, result switch
                {
                    ProcResult.InvalidState => "This claim has already been submitted.",
                    ProcResult.ValidationFailed => "Upload the Eagle report, the insurance estimate and at least one photo before submitting.",
                    _ => null,
                });
            }

            await _notificationService.ClaimSubmittedAsync(claimId, userId, token);
            return ServiceResult.Ok();
        }

        public async Task<ServiceResult> ProvideInfoAsync(int claimId, int contractorId, int userId, string? message, CancellationToken token)
        {
            var result = await _claimRepository.ProvideInfoAsync(claimId, contractorId, userId, message, token);

            return ServiceResult.From(result, result == ProcResult.InvalidState ? "No information has been requested for this claim." : null);
        }

        // ---------- team ----------

        public async Task<ServiceResult> AssignAsync(int claimId, int? assignedToUserId, int userId, AccessScope scope, CancellationToken token)
        {
            var result = await _claimRepository.AssignAsync(claimId, assignedToUserId, userId, scope, token);

            return ServiceResult.From(result, result switch
            {
                ProcResult.InvalidState => "Findings have already been sent for this claim.",
                ProcResult.ValidationFailed => "The assignee must be an active admin, or the reviewer who manages this contractor.",
                _ => null,
            });
        }

        public async Task<ServiceResult> RequestInfoAsync(int claimId, int userId, string message, AccessScope scope, CancellationToken token)
        {
            var result = await _claimRepository.RequestInfoAsync(claimId, userId, message, scope, token);
            if (result != ProcResult.Ok)
            {
                return ServiceResult.Fail(result, result == ProcResult.InvalidState
                    ? "Information can only be requested on New or In review claims."
                    : null);
            }

            await _notificationService.InfoRequestedAsync(claimId, message.Trim(), userId, token);
            return ServiceResult.Ok();
        }

        public async Task<ServiceResult> SendFindingsAsync(int claimId, int userId, AccessScope scope, CancellationToken token)
        {
            var result = await _claimRepository.SendFindingsAsync(claimId, userId, scope, token);
            if (result != ProcResult.Ok)
            {
                return ServiceResult.Fail(result, result switch
                {
                    ProcResult.InvalidState => "Findings have already been sent for this claim.",
                    ProcResult.ValidationFailed => "Add at least one finding before sending.",
                    _ => null,
                });
            }

            await _notificationService.FindingsSentAsync(claimId, userId, token);
            return ServiceResult.Ok();
        }
    }
}
