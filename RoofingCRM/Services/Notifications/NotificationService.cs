using Microsoft.Extensions.Options;
using RoofingCRM.DataLayer;
using RoofingCRM.DataLayer.Entities.Claims;
using RoofingCRM.DataLayer.Interfaces.Claims;
using RoofingCRM.DataLayer.Interfaces.Contractors;
using RoofingCRM.Infrastructure.Notifications;
using RoofingCRM.Services.Interfaces.Notifications;

namespace RoofingCRM.Services.Notifications
{
    /// <summary>
    /// Sends the workflow emails after a status change has been committed, and logs each one as a
    /// ClaimEvent. A failed email never fails the request: the status change already happened.
    /// </summary>
    public class NotificationService(IEmailSender emailSender, IClaimRepository claimRepository, IContractorRepository contractorRepository,
        IOptions<NotificationOptions> options, ILogger<NotificationService> logger) : INotificationService
    {
        private readonly IEmailSender _emailSender = emailSender;
        private readonly IClaimRepository _claimRepository = claimRepository;
        private readonly IContractorRepository _contractorRepository = contractorRepository;
        private readonly NotificationOptions _options = options.Value;
        private readonly ILogger<NotificationService> _logger = logger;

        /// <summary>
        /// Tells the team member who manages the company. An unassigned company only admins can see, so
        /// that goes to the shared team inbox instead.
        /// </summary>
        public Task ClaimSubmittedAsync(int claimId, int actorUserId, CancellationToken token) => SafeAsync(claimId, async () =>
        {
            var claim = await _claimRepository.GetHeaderForSystemAsync(claimId, token);
            if (claim is null)
            {
                return;
            }

            var contractor = await _contractorRepository.GetByIdAsync(claim.ContractorId, AccessScope.Unrestricted, token);
            var to = !string.IsNullOrWhiteSpace(contractor?.AccountManagerEmail) ? contractor.AccountManagerEmail : _options.TeamEmail;
            if (string.IsNullOrWhiteSpace(to))
            {
                return;
            }

            await _emailSender.SendAsync(to,
                $"New claim: {claim.HomeownerName} ({claim.ClaimNumber})",
                $"{claim.ContractorName} submitted a claim for review.\n{_options.AppBaseUrl}/review/{claimId}", token);
            await _claimRepository.CreateEventAsync(claimId, "TeamNotified", to, isInternal: true, actorUserId, token);
        });

        public Task InfoRequestedAsync(int claimId, string message, int actorUserId, CancellationToken token) =>
            NotifyContractorAsync(claimId, actorUserId, token,
                c => ($"More information needed: {c.HomeownerName} ({c.ClaimNumber})",
                      $"Our review team needs more information on this claim:\n\n{message}\n\n{_options.AppBaseUrl}/claims/{claimId}"));

        public Task FindingsSentAsync(int claimId, int actorUserId, CancellationToken token) =>
            NotifyContractorAsync(claimId, actorUserId, token,
                c => ($"Review complete: {c.HomeownerName} ({c.ClaimNumber})",
                      $"Your claim review is ready.\n{_options.AppBaseUrl}/claims/{claimId}"));

        private Task NotifyContractorAsync(int claimId, int actorUserId, CancellationToken token,
            Func<ClaimHeader, (string Subject, string Body)> compose) => SafeAsync(claimId, async () =>
        {
            var claim = await _claimRepository.GetHeaderForSystemAsync(claimId, token);
            if (claim is null)
            {
                return;
            }

            var contractor = await _contractorRepository.GetByIdAsync(claim.ContractorId, AccessScope.Unrestricted, token);
            if (string.IsNullOrWhiteSpace(contractor?.Email))
            {
                return;
            }

            var (subject, body) = compose(claim);
            await _emailSender.SendAsync(contractor.Email, subject, body, token);
            await _claimRepository.CreateEventAsync(claimId, "ContractorNotified", contractor.Email, isInternal: false, actorUserId, token);
        });

        private async Task SafeAsync(int claimId, Func<Task> work)
        {
            try
            {
                await work();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Notification failed for claim {ClaimId}", claimId);
            }
        }
    }
}
