using Microsoft.Extensions.Options;
using RoofingCRM.DataLayer;
using RoofingCRM.DataLayer.Interfaces.Claims;
using RoofingCRM.DTO.Requests.Claims;
using RoofingCRM.DTO.Responses.Claims;
using RoofingCRM.Infrastructure.Storage;
using RoofingCRM.Services.Interfaces.Claims;

namespace RoofingCRM.Services.Claims
{
    public class ClaimFileService(IClaimFileRepository claimFileRepository, BlobStorage storage, IOptions<BlobStorageOptions> storageOptions)
        : IClaimFileService
    {
        private readonly IClaimFileRepository _claimFileRepository = claimFileRepository;
        private readonly BlobStorage _storage = storage;
        private readonly BlobStorageOptions _storageOptions = storageOptions.Value;

        public async Task<ServiceResult<StartUploadResponseDTO>> StartUploadAsync(int claimId, AccessScope scope, int userId,
            StartUploadRequestDTO request, CancellationToken token)
        {
            // Validated by the DTO, so the content type is one of the allowed ones.
            var contentType = request.ContentType!.ToLowerInvariant();
            var blobName = ClaimFileRules.NewBlobName(claimId, contentType);

            var (result, claimFileId) = await _claimFileRepository.CreateAsync(claimId, scope, userId, request.FileTypeId,
                Path.GetFileName(request.FileName.Trim()), _storage.Container, blobName, contentType, token);

            if (result != ProcResult.Ok)
            {
                return ServiceResult<StartUploadResponseDTO>.Fail(result, result == ProcResult.InvalidState
                    ? "Files can't be added to this claim in its current status."
                    : null);
            }

            var (url, expires) = _storage.GetUploadUrl(blobName);
            return ServiceResult<StartUploadResponseDTO>.Ok(new StartUploadResponseDTO
            {
                ClaimFileId = claimFileId,
                UploadUrl = url,
                ExpiresAt = expires,
                RequiredHeaders = new Dictionary<string, string>
                {
                    ["x-ms-blob-type"] = "BlockBlob",
                    ["Content-Type"] = contentType,
                },
            });
        }

        public async Task<ServiceResult> CompleteUploadAsync(int claimId, int claimFileId, AccessScope scope, int userId, CancellationToken token)
        {
            var file = await _claimFileRepository.GetByIdAsync(claimFileId, claimId, scope, token);
            if (file is null)
            {
                return ServiceResult.Fail(ProcResult.NotFound, "File not found.");
            }

            var size = await _storage.GetSizeAsync(file.BlobContainer, file.BlobName, token);
            if (size is null)
            {
                return ServiceResult.Fail(ProcResult.ValidationFailed, "The file has not been uploaded yet.");
            }

            if (size == 0 || size > _storageOptions.MaxUploadBytes)
            {
                await _storage.DeleteIfExistsAsync(file.BlobContainer, file.BlobName, token);
                return ServiceResult.Fail(ProcResult.ValidationFailed,
                    $"Files must be between 1 byte and {_storageOptions.MaxUploadBytes / (1024 * 1024)} MB.");
            }

            var result = await _claimFileRepository.MarkUploadedAsync(claimFileId, claimId, scope, userId, size.Value, token);
            return ServiceResult.From(result);
        }

        public async Task<ServiceResult<DownloadResponseDTO>> GetDownloadUrlAsync(int claimId, int claimFileId, AccessScope scope, CancellationToken token,
            bool inline = false)
        {
            var file = await _claimFileRepository.GetByIdAsync(claimFileId, claimId, scope, token);
            if (file is null || !file.IsUploaded)
            {
                return ServiceResult<DownloadResponseDTO>.Fail(ProcResult.NotFound, "File not found.");
            }

            var (url, expires) = _storage.GetDownloadUrl(file.BlobContainer, file.BlobName, file.OriginalFileName,
                inline ? file.ContentType : null);
            return ServiceResult<DownloadResponseDTO>.Ok(new DownloadResponseDTO { Url = url, ExpiresAt = expires });
        }

        public async Task<ServiceResult> DeleteAsync(int claimId, int claimFileId, int contractorId, int userId, CancellationToken token)
        {
            var result = await _claimFileRepository.DeleteAsync(claimFileId, claimId, contractorId, userId, token);

            return ServiceResult.From(result, result == ProcResult.InvalidState
                ? "Files can't be removed from this claim in its current status."
                : null);
        }
    }
}
