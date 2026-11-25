using Microsoft.Extensions.Options;
using RoofingCRM.Auth;
using RoofingCRM.DataLayer;
using RoofingCRM.DataLayer.Entities.Contractors;
using RoofingCRM.DataLayer.Interfaces.Contractors;
using RoofingCRM.DTO.Requests.Invites;
using RoofingCRM.DTO.Responses.Invites;
using RoofingCRM.Infrastructure.Notifications;
using RoofingCRM.Services.Interfaces.Invites;
using System.Net;

namespace RoofingCRM.Services.Invites
{
    public class InviteService(Auth0Management auth0, IContractorRepository contractorRepository, IEmailSender emailSender,
        IOptions<NotificationOptions> notificationOptions, IOptions<Auth0ManagementOptions> managementOptions,
        IOptions<Auth0Options> auth0Options, ILogger<InviteService> logger) : IInviteService
    {
        private readonly Auth0Management _auth0 = auth0;
        private readonly IContractorRepository _contractorRepository = contractorRepository;
        private readonly IEmailSender _emailSender = emailSender;
        private readonly NotificationOptions _notificationOptions = notificationOptions.Value;
        private readonly Auth0ManagementOptions _managementOptions = managementOptions.Value;
        private readonly Auth0Options _auth0Options = auth0Options.Value;
        private readonly ILogger<InviteService> _logger = logger;

        public async Task<InviteResult> InviteAsync(InviteRequestDTO request, CancellationToken token)
        {
            if (CheckConfigured() is { } notConfigured)
            {
                return notConfigured;
            }

            Contractor? company = null;
            if (request.Role == Roles.Contractor)
            {
                company = await _contractorRepository.GetByIdAsync(request.ContractorId!.Value, AccessScope.Unrestricted, token);
                if (company is not { IsActive: true })
                {
                    return InviteResult.Fail(InviteOutcome.InvalidContractor, "Contractor not found or inactive.");
                }
            }

            var address = request.Email.Trim();
            // Exactly the shape the post-login Action turns into token claims.
            object appMetadata = request.Role == Roles.Contractor
                ? new { role = request.Role, contractorId = request.ContractorId }
                : new { role = request.Role };

            try
            {
                var userId = await _auth0.CreateUserAsync(address, request.Name?.Trim(), appMetadata, token);
                return InviteResult.Sent(await DeliverAsync(userId, address, request.Name, company?.Name, token));
            }
            catch (Auth0ManagementException ex) when (ex.Status == HttpStatusCode.Conflict)
            {
                return InviteResult.Fail(InviteOutcome.AlreadyExists,
                    "A user with this email already exists. Use resend to send a new link.");
            }
            catch (Auth0ManagementException ex)
            {
                return ProviderFailed(ex);
            }
        }

        public async Task<InviteResult> ResendAsync(string email, CancellationToken token)
        {
            if (CheckConfigured() is { } notConfigured)
            {
                return notConfigured;
            }

            try
            {
                var user = await _auth0.FindByEmailAsync(email.Trim(), token);
                if (user is null)
                {
                    return InviteResult.Fail(InviteOutcome.UserNotFound, "No user with this email.");
                }

                return InviteResult.Sent(await DeliverAsync(user.UserId, user.Email ?? email.Trim(), user.Name, null, token));
            }
            catch (Auth0ManagementException ex)
            {
                return ProviderFailed(ex);
            }
        }

        /// <summary>Gets the set-password link to the user, by whichever sender is configured.</summary>
        private async Task<InviteResponseDTO> DeliverAsync(string userId, string address, string? name, string? companyName, CancellationToken token)
        {
            if (_managementOptions.Auth0SendsInvites)
            {
                await _auth0.SendPasswordEmailAsync(address, token);
                return new InviteResponseDTO { AuthId = userId, Email = address, SentBy = "Auth0" };
            }

            var (link, expires) = await _auth0.CreatePasswordLinkAsync(userId, _notificationOptions.AppBaseUrl, token);
            await SendInviteEmailAsync(address, name, companyName, link, expires, token);
            return new InviteResponseDTO { AuthId = userId, Email = address, SentBy = "App", LinkExpiresAt = expires };
        }

        private Task SendInviteEmailAsync(string to, string? name, string? companyName, Uri link, DateTimeOffset expires, CancellationToken token)
        {
            var greeting = string.IsNullOrWhiteSpace(name) ? "Hello," : $"Hello {name.Trim()},";
            var forCompany = companyName is null ? "" : $" for {companyName}";
            return _emailSender.SendAsync(to, "You've been invited to Roofing Claims",
                $"""
                {greeting}

                An account has been created for you{forCompany}. Set your password here:
                {link}

                This link works once and expires {expires:MMMM d, yyyy} (UTC). After setting your
                password you'll be taken to the sign-in page.
                """, token);
        }

        /// <summary>Checked before creating anything, so a missing setting never leaves a half-invited user.</summary>
        private InviteResult? CheckConfigured()
        {
            string? missing = !_auth0.IsConfigured ? "Auth0:Management:ClientId and ClientSecret"
                : _managementOptions.Auth0SendsInvites && string.IsNullOrWhiteSpace(_auth0Options.ClientId) ? "Auth0:ClientId (the SPA app's Client ID)"
                : null;

            return missing is null ? null : InviteResult.Fail(InviteOutcome.NotConfigured, $"Invites need {missing} (see README).");
        }

        private InviteResult ProviderFailed(Auth0ManagementException ex)
        {
            _logger.LogError(ex, "Auth0 Management call failed");
            return InviteResult.Fail(InviteOutcome.ProviderFailed, "The identity provider rejected the request. Check the API logs.");
        }
    }
}
