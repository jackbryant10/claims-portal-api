using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using RoofingCRM.Auth;
using RoofingCRM.DataLayer;
using RoofingCRM.DataLayer.Entities.Invites;
using RoofingCRM.DataLayer.Interfaces.Invites;
using RoofingCRM.DTO.Requests.Invites;
using RoofingCRM.DTO.Responses.Invites;
using RoofingCRM.Infrastructure.Notifications;
using RoofingCRM.Services.Interfaces.Invites;

namespace RoofingCRM.Services.Invites
{
    public sealed class InvitationOptions
    {
        public const string Section = "Invitations";

        /// <summary>How long an invite link works. Resending gives a fresh link and a fresh period.</summary>
        public int LinkDays { get; set; } = 7;
    }

    public class InviteService(IInvitationRepository invitations, IIdentityAdmin identity, IEmailSender emailSender,
        IOptions<NotificationOptions> notificationOptions, IOptions<InvitationOptions> invitationOptions,
        ILogger<InviteService> logger) : IInviteService
    {
        private const string LinkNotUsable = "This invite link is invalid, has expired or has already been used. Ask for a new one.";

        private readonly NotificationOptions _notify = notificationOptions.Value;
        private readonly InvitationOptions _options = invitationOptions.Value;

        // ---------- team ----------

        public async Task<InviteResult<InviteResponseDTO>> CreateAsync(InviteRequestDTO request, int userId, AccessScope scope,
            CancellationToken token)
        {
            var isReviewer = scope.TeamScopeUserId is not null;
            if (isReviewer && request.Role != Roles.Contractor)
                return Fail(InviteOutcome.Forbidden, "Only admins can invite team members.");
            if (isReviewer && request.AccountManagerUserId is not null && request.AccountManagerUserId != userId)
                return Fail(InviteOutcome.Forbidden, "Companies you create are assigned to you. Ask an admin to reassign it.");

            var companyName = string.IsNullOrWhiteSpace(request.CompanyName) ? null : request.CompanyName.Trim();
            var link = NewLink();

            var (result, invitationId) = await invitations.CreateAsync(new NewInvitation(
                Email: request.Email.Trim().ToLowerInvariant(),
                Name: request.Name,
                Role: request.Role,
                ContractorId: request.ContractorId,
                CompanyName: companyName,
                AccountManagerUserId: companyName is null ? null : request.AccountManagerUserId ?? userId,
                InvitedByUserId: userId,
                TokenHash: link.Hash,
                ExpiresAt: link.ExpiresAt), scope, token);

            if (result != ProcResult.Ok)
            {
                return result switch
                {
                    ProcResult.NotFound => Fail(InviteOutcome.NotFound, "Contractor not found."),
                    ProcResult.InvalidState => Fail(InviteOutcome.Conflict,
                        "This email already has an account or an open invite. Resend the open invite instead."),
                    _ => Fail(InviteOutcome.Invalid, "The account manager must be an active reviewer or admin."),
                };
            }

            var invite = (await invitations.GetByIdAsync(invitationId, AccessScope.Unrestricted, token))!;
            return InviteResult<InviteResponseDTO>.Ok(await SendAsync(invite, link, token));
        }

        public async Task<List<InviteResponseDTO>> GetOpenAsync(AccessScope scope, CancellationToken token) =>
            (await invitations.GetOpenAsync(scope, token)).Select(ToDTO).ToList();

        public async Task<InviteResult<InviteResponseDTO>> ResendAsync(int invitationId, AccessScope scope, CancellationToken token)
        {
            var link = NewLink();
            if (await invitations.RefreshAsync(invitationId, link.Hash, link.ExpiresAt, scope, token) != ProcResult.Ok)
                return Fail(InviteOutcome.NotFound, "Invite not found.");

            var invite = (await invitations.GetByIdAsync(invitationId, scope, token))!;
            return InviteResult<InviteResponseDTO>.Ok(await SendAsync(invite, link, token));
        }

        public async Task<InviteResult<bool>> RevokeAsync(int invitationId, int userId, AccessScope scope, CancellationToken token) =>
            await invitations.RevokeAsync(invitationId, userId, scope, token) == ProcResult.Ok
                ? InviteResult<bool>.Ok(true)
                : InviteResult<bool>.Fail(InviteOutcome.NotFound, "Invite not found.");

        // ---------- invitee ----------

        public async Task<InviteLookupResponseDTO?> LookupAsync(string inviteToken, CancellationToken token)
        {
            var invite = await invitations.GetUsableByTokenAsync(Hash(inviteToken), token);
            return invite is null ? null : new InviteLookupResponseDTO
            {
                Email = invite.Email,
                Name = invite.Name,
                Role = invite.Role,
                CompanyName = invite.ContractorName,
                InvitedByName = invite.InvitedByName,
                ExpiresAt = invite.ExpiresAt,
            };
        }

        public async Task<InviteResult<RedeemInviteResponseDTO>> RedeemAsync(string inviteToken, string authId, CancellationToken token)
        {
            if (!identity.IsConfigured)
                return RedeemFail(InviteOutcome.NotConfigured, "Sign-up is not configured yet (Auth0:Management). Contact support.");

            var invite = await invitations.GetUsableByTokenAsync(Hash(inviteToken), token);
            if (invite is null)
                return RedeemFail(InviteOutcome.NotFound, LinkNotUsable);

            IdentityUser? user;
            try
            {
                user = await identity.GetUserAsync(authId, token);
            }
            catch (IdentityProviderException ex)
            {
                return RedeemProviderFailed(ex);
            }

            if (user is null)
                return RedeemFail(InviteOutcome.Forbidden, "Your sign-in could not be found. Sign out and try the link again.");
            if (user.Role is not null)
                return RedeemFail(InviteOutcome.Conflict, "Your account is already set up. Sign in normally.");
            if (!string.Equals(user.Email?.Trim(), invite.Email, StringComparison.OrdinalIgnoreCase))
                return RedeemFail(InviteOutcome.Forbidden,
                    $"This invite was sent to {invite.Email}. Sign out, then sign up or sign in with that email address.");

            // Claim first so the link can never be used twice, even by two people at once.
            if (await invitations.ClaimAsync(invite.InvitationId, authId, token) != ProcResult.Ok)
                return RedeemFail(InviteOutcome.NotFound, LinkNotUsable);

            try
            {
                await identity.SetAccessAsync(authId, invite.Role, invite.ContractorId, markEmailVerified: !user.EmailVerified,
                    name: NameToSet(user, invite.Name), token);
            }
            catch (IdentityProviderException ex)
            {
                await invitations.ReleaseAsync(invite.InvitationId, authId, CancellationToken.None);
                return RedeemProviderFailed(ex);
            }

            logger.LogInformation("Invite {InvitationId} redeemed by {AuthId} as {Role} (contractor {ContractorId})",
                invite.InvitationId, authId, invite.Role, invite.ContractorId);
            return InviteResult<RedeemInviteResponseDTO>.Ok(new RedeemInviteResponseDTO { Role = invite.Role, ContractorId = invite.ContractorId });
        }

        // ---------- helpers ----------

        /// <summary>
        /// The invite's name, if the user doesn't have a real one yet. Auth0 names a database sign-up
        /// after its email address, which is what would otherwise show in the app (e.g. the "Managed by"
        /// list). A name they brought with them (Google sign-in) is kept.
        /// </summary>
        internal static string? NameToSet(IdentityUser user, string? inviteName)
        {
            if (string.IsNullOrWhiteSpace(inviteName))
                return null;
            var current = user.Name?.Trim();
            var placeholder = string.IsNullOrEmpty(current)
                || string.Equals(current, user.Email?.Trim(), StringComparison.OrdinalIgnoreCase);
            return placeholder ? inviteName.Trim() : null;
        }

        private sealed record Link(string Token, byte[] Hash, DateTime ExpiresAt);

        /// <summary>256 random bits, URL-safe. Only the hash is stored.</summary>
        private Link NewLink()
        {
            var raw = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
            return new Link(raw, Hash(raw), DateTime.UtcNow.AddDays(_options.LinkDays));
        }

        private static byte[] Hash(string inviteToken) => SHA256.HashData(Encoding.UTF8.GetBytes(inviteToken.Trim()));

        private string JoinUrl(string inviteToken) => $"{_notify.AppBaseUrl.TrimEnd('/')}/join?invite={inviteToken}";

        /// <summary>Emails the link. A failed send does not fail the request: the response carries the link.</summary>
        private async Task<InviteResponseDTO> SendAsync(Invitation invite, Link link, CancellationToken token)
        {
            var dto = ToDTO(invite);
            dto.InviteUrl = JoinUrl(link.Token);

            var greeting = string.IsNullOrWhiteSpace(invite.Name) ? "Hello," : $"Hello {invite.Name.Trim()},";
            var joining = invite.ContractorName is null ? "the Claims Portal review team" : $"{invite.ContractorName} on Claims Portal";
            var from = invite.InvitedByName ?? "Our team";
            try
            {
                await emailSender.SendAsync(invite.Email, $"{from} invited you to Claims Portal",
                    $"""
                    {greeting}

                    {from} invited you to join {joining}. Create your account here:
                    {dto.InviteUrl}

                    Use this email address ({invite.Email}) when you sign up. The link works once and
                    expires on {invite.ExpiresAt:MMMM d, yyyy} (UTC).
                    """, token);
                dto.EmailSent = true;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Invite email to {Email} failed (invitation {InvitationId})", invite.Email, invite.InvitationId);
                dto.EmailSent = false;
            }
            return dto;
        }

        private static InviteResponseDTO ToDTO(Invitation i) => new()
        {
            InvitationId = i.InvitationId,
            Email = i.Email,
            Name = i.Name,
            Role = i.Role,
            ContractorId = i.ContractorId,
            ContractorName = i.ContractorName,
            InvitedByName = i.InvitedByName,
            CreatedAt = i.CreatedAt,
            ExpiresAt = i.ExpiresAt,
            IsExpired = i.IsExpired,
        };

        private static InviteResult<InviteResponseDTO> Fail(InviteOutcome outcome, string detail) =>
            InviteResult<InviteResponseDTO>.Fail(outcome, detail);

        private static InviteResult<RedeemInviteResponseDTO> RedeemFail(InviteOutcome outcome, string detail) =>
            InviteResult<RedeemInviteResponseDTO>.Fail(outcome, detail);

        private InviteResult<RedeemInviteResponseDTO> RedeemProviderFailed(IdentityProviderException ex)
        {
            logger.LogError(ex, "Identity provider call failed during invite redeem");
            return RedeemFail(InviteOutcome.ProviderFailed, "Your account could not be set up right now. Try the link again in a minute.");
        }
    }
}
