using Microsoft.Extensions.Options;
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

        public Task ClaimSubmittedAsync(int claimId, int actorUserId, CancellationToken token) => SafeAsync(claimId, async () =>
        {
            if (string.IsNullOrWhiteSpace(_options.TeamEmail))
            {
                return;
            }

            var claim = await _claimRepository.GetHeaderForSystemAsync(claimId, token);
            if (claim is null)
            {
                return;
            }

            await _emailSender.SendAsync(_options.TeamEmail,
                $"New claim: {claim.HomeownerName} ({claim.ClaimNumber})",
                $"{claim.ContractorName} submitted a claim for review.\n{_options.AppBaseUrl}/claims/{claimId}", token);
            await _claimRepository.CreateEventAsync(claimId, "TeamNotified", _options.TeamEmail, isInternal: true, actorUserId, token);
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

            var contractor = await _contractorRepository.GetByIdAsync(claim.ContractorId, token);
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
