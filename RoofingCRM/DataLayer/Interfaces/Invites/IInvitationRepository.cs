using RoofingCRM.DataLayer.Entities.Invites;

namespace RoofingCRM.DataLayer.Interfaces.Invites
{
    /// <summary>
    /// dbo.Invitation. Team calls take the caller's <see cref="AccessScope"/>: a reviewer only sees and
    /// manages invites for the companies they manage. The token calls are for the anonymous join page
    /// and the redeem step, so they are unscoped; the token itself is the credential.
    /// </summary>
    public interface IInvitationRepository
    {
        /// <returns>
        /// NotFound: company missing/inactive/out of scope. InvalidState: the email already has an account
        /// or a usable invite. ValidationFailed: bad role/company combination or account manager.
        /// </returns>
        Task<(ProcResult Result, int InvitationId)> CreateAsync(NewInvitation invite, AccessScope scope, CancellationToken token);

        Task<List<Invitation>> GetOpenAsync(AccessScope scope, CancellationToken token);

        /// <returns>Null when the invite is not open or not visible to the caller.</returns>
        Task<Invitation?> GetByIdAsync(int invitationId, AccessScope scope, CancellationToken token);

        /// <returns>Null unless the invite is open, unexpired and its company still active.</returns>
        Task<Invitation?> GetUsableByTokenAsync(byte[] tokenHash, CancellationToken token);

        /// <summary>Replaces the link and expiry of an open invite.</summary>
        Task<ProcResult> RefreshAsync(int invitationId, byte[] tokenHash, DateTime expiresAt, AccessScope scope, CancellationToken token);

        Task<ProcResult> RevokeAsync(int invitationId, int userId, AccessScope scope, CancellationToken token);

        /// <summary>Marks the invite used by <paramref name="authId"/>. InvalidState if it is no longer usable.</summary>
        Task<ProcResult> ClaimAsync(int invitationId, string authId, CancellationToken token);

        /// <summary>Undoes <see cref="ClaimAsync"/> after a failed identity-provider update.</summary>
        Task ReleaseAsync(int invitationId, string authId, CancellationToken token);
    }
}
