using RoofingCRM.DataLayer;
using RoofingCRM.DTO.Requests.Claims;
using RoofingCRM.DTO.Responses.Claims;

namespace RoofingCRM.Services.Interfaces.Claims
{
    /// <summary>
    /// Upload flow (the bytes never pass through the API):
    ///   1. <see cref="StartUploadAsync"/>    -> file row + write SAS URL
    ///   2. the browser PUTs the file to the SAS URL (header x-ms-blob-type: BlockBlob)
    ///   3. <see cref="CompleteUploadAsync"/> -> checks the blob and marks it uploaded
    /// Download: <see cref="GetDownloadUrlAsync"/> -> read SAS URL (inline: shown in the browser, for previews).
    /// <para>scope is the caller's <see cref="AccessScope"/>, from the token.</para>
    /// </summary>
    public interface IClaimFileService
    {
        Task<ServiceResult<StartUploadResponseDTO>> StartUploadAsync(int claimId, AccessScope scope, int userId,
            StartUploadRequestDTO request, CancellationToken token);
        Task<ServiceResult> CompleteUploadAsync(int claimId, int claimFileId, AccessScope scope, int userId, CancellationToken token);
        Task<ServiceResult<DownloadResponseDTO>> GetDownloadUrlAsync(int claimId, int claimFileId, AccessScope scope, CancellationToken token,
            bool inline = false);
        Task<ServiceResult> DeleteAsync(int claimId, int claimFileId, int contractorId, int userId, CancellationToken token);
    }
}
