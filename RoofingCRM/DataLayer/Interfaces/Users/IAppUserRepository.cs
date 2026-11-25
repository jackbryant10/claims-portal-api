using RoofingCRM.DataLayer.Entities.Users;

namespace RoofingCRM.DataLayer.Interfaces.Users
{
    public interface IAppUserRepository
    {
        /// <summary>
        /// Mirrors the signed-in Auth0 user into dbo.AppUser. Fails (non-Ok) when the user's
        /// contractor company is missing or inactive.
        /// </summary>
        Task<(ProcResult Result, int UserId)> UpsertAsync(string authId, string? email, string? displayName, string role,
            int? contractorId, CancellationToken token);

        /// <summary>Reviewers and admins, for the assign dropdown.</summary>
        Task<List<TeamUser>> GetTeamAsync(CancellationToken token);
    }
}
