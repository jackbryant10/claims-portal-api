using RoofingCRM.DTO.Requests.Claims;
using RoofingCRM.DTO.Responses.Claims;

namespace RoofingCRM.Services.Interfaces.Claims
{
    /// <summary>
    /// Upload flow (the bytes never pass through the API):
    ///   1. <see cref="StartUploadAsync"/>    -> file row + write SAS URL
    ///   2. the browser PUTs the file to the SAS URL (header x-ms-blob-type: BlockBlob)
    ///   3. <see cref="CompleteUploadAsync"/> -> checks the blob and marks it uploaded
    /// Download: <see cref="GetDownloadUrlAsync"/> -> read SAS URL.
    /// <para>scopeContractorId is the caller's company for contractors and null for the team.</para>
    /// </summary>
    public interface IClaimFileService
    {
        Task<ServiceResult<StartUploadResponseDTO>> StartUploadAsync(int claimId, int? scopeContractorId, int userId,
            StartUploadRequestDTO request, CancellationToken token);
        Task<ServiceResult> CompleteUploadAsync(int claimId, int claimFileId, int? scopeContractorId, int userId, CancellationToken token);
        Task<ServiceResult<DownloadResponseDTO>> GetDownloadUrlAsync(int claimId, int claimFileId, int? scopeContractorId, CancellationToken token);
        Task<ServiceResult> DeleteAsync(int claimId, int claimFileId, int contractorId, int userId, CancellationToken token);
    }
}
