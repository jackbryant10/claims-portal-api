using RoofingCRM.DataLayer.Entities.Contractors;

namespace RoofingCRM.DataLayer.Interfaces.Contractors
{
    /// <summary>
    /// Contractor companies. Reads take the caller's (team) <see cref="AccessScope"/>: a reviewer sees
    /// only the companies they manage. Writes are admin only, enforced by the endpoint policy.
    /// </summary>
    public interface IContractorRepository
    {
        Task<List<Contractor>> GetAllAsync(bool includeInactive, AccessScope scope, CancellationToken token);

        /// <returns>Null when the company does not exist or is outside <paramref name="scope"/>.</returns>
        Task<Contractor?> GetByIdAsync(int contractorId, AccessScope scope, CancellationToken token);

        /// <param name="accountManagerUserId">Optional; must be an active Reviewer or Admin (else ValidationFailed).</param>
        Task<(ProcResult Result, int ContractorId)> CreateAsync(string name, string? email, string? phone,
            int? accountManagerUserId, CancellationToken token);

        Task<ProcResult> UpdateAsync(int contractorId, string name, string? email, string? phone, bool isActive, CancellationToken token);

        /// <summary>
        /// Hands the company to another team member (null = unassigned, admins only). Open claims assigned
        /// to a reviewer who can no longer see them become unassigned.
        /// </summary>
        Task<ProcResult> SetAccountManagerAsync(int contractorId, int? accountManagerUserId, int userId, CancellationToken token);
    }
}
