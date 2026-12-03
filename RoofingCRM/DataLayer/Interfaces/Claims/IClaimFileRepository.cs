using RoofingCRM.DataLayer.Entities.Claims;

namespace RoofingCRM.DataLayer.Interfaces.Claims
{
    /// <summary>
    /// Claim file rows. The bytes live in blob storage; these procs only track them.
    /// <see cref="AccessScope"/> parameters are the caller's scope: their company for contractors,
    /// their managed companies for reviewers, unrestricted for admins.
    /// </summary>
    public interface IClaimFileRepository
    {
        Task<(ProcResult Result, int ClaimFileId)> CreateAsync(int claimId, AccessScope scope, int userId, byte fileTypeId,
            string originalFileName, string blobContainer, string blobName, string contentType, CancellationToken token);

        /// <returns>Null when the file does not exist or is not visible to the caller.</returns>
        Task<ClaimFile?> GetByIdAsync(int claimFileId, int claimId, AccessScope scope, CancellationToken token);

        Task<ProcResult> MarkUploadedAsync(int claimFileId, int claimId, AccessScope scope, int userId, long sizeBytes, CancellationToken token);

        Task<ProcResult> DeleteAsync(int claimFileId, int claimId, int contractorId, int userId, CancellationToken token);
    }
}
