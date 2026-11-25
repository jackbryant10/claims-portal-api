using RoofingCRM.DataLayer;
using RoofingCRM.DTO.Requests.Invites;
using RoofingCRM.DTO.Responses.Invites;
using RoofingCRM.Services.Invites;

namespace RoofingCRM.Services.Interfaces.Invites
{
    /// <summary>
    /// Sign-up invites. A team member invites someone by email (a contractor into a company they manage,
    /// or a new company that they then manage; admins can also invite team members). The invitee opens
    /// the link, signs up in Auth0, and the web app calls <see cref="RedeemAsync"/>, which writes their
    /// role and company into Auth0 app_metadata. Nothing is created in Auth0 until then.
    /// </summary>
    public interface IInviteService
    {
        Task<InviteResult<InviteResponseDTO>> CreateAsync(InviteRequestDTO request, int userId, AccessScope scope, CancellationToken token);

        Task<List<InviteResponseDTO>> GetOpenAsync(AccessScope scope, CancellationToken token);

        /// <summary>New link (the old one stops working), fresh expiry, email sent again.</summary>
        Task<InviteResult<InviteResponseDTO>> ResendAsync(int invitationId, AccessScope scope, CancellationToken token);

        Task<InviteResult<bool>> RevokeAsync(int invitationId, int userId, AccessScope scope, CancellationToken token);

        /// <summary>For the anonymous join page. Null unless the link can still be used.</summary>
        Task<InviteLookupResponseDTO?> LookupAsync(string inviteToken, CancellationToken token);

        /// <param name="authId">The signed-in user's "sub". They must have no role yet and the invite's email.</param>
        Task<InviteResult<RedeemInviteResponseDTO>> RedeemAsync(string inviteToken, string authId, CancellationToken token);
    }
}
