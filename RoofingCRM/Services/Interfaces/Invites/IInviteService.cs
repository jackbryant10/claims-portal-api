using RoofingCRM.DTO.Requests.Invites;
using RoofingCRM.Services.Invites;

namespace RoofingCRM.Services.Interfaces.Invites
{
    /// <summary>
    /// Admin onboarding. Creates the Auth0 user with role/contractorId already in app_metadata, then
    /// gets them a one-time link where they set their own password. The dbo.AppUser row appears on
    /// their first sign-in (AppUserUpsert).
    /// </summary>
    public interface IInviteService
    {
        Task<InviteResult> InviteAsync(InviteRequestDTO request, CancellationToken token);

        /// <summary>A fresh set-password link, e.g. after the first one expired.</summary>
        Task<InviteResult> ResendAsync(string email, CancellationToken token);
    }
}
