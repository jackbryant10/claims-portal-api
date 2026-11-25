using RoofingCRM.DataLayer.Entities.Claims;

namespace RoofingCRM.DataLayer.Interfaces.Claims
{
    /// <summary>
    /// Claim file rows. The bytes live in blob storage; these procs only track them.
    /// <paramref name="scopeContractorId"/> parameters are the caller's company for contractors and
    /// null for the team.
    /// </summary>
    public interface IClaimFileRepository
    {
        Task<(ProcResult Result, int ClaimFileId)> CreateAsync(int claimId, int? scopeContractorId, int userId, byte fileTypeId,
            string originalFileName, string blobContainer, string blobName, string contentType, CancellationToken token);

        /// <returns>Null when the file does not exist or is not visible to the caller.</returns>
        Task<ClaimFile?> GetByIdAsync(int claimFileId, int claimId, int? scopeContractorId, CancellationToken token);

        Task<ProcResult> MarkUploadedAsync(int claimFileId, int claimId, int? scopeContractorId, int userId, long sizeBytes, CancellationToken token);

        Task<ProcResult> DeleteAsync(int claimFileId, int claimId, int contractorId, int userId, CancellationToken token);
    }
}
