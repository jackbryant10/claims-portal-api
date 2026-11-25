using Microsoft.Data.SqlClient;
using RoofingCRM.DataLayer.Entities.Claims;
using RoofingCRM.DataLayer.Interfaces.Claims;
using System.Data;

using static RoofingCRM.DataLayer.Repository.Utils;

namespace RoofingCRM.DataLayer.Repository.Claims
{
    public class ClaimFileRepository(IConfiguration configuration) : IClaimFileRepository
    {
        private readonly string _connectionString = GetConnectionString(configuration);

        public async Task<(ProcResult Result, int ClaimFileId)> CreateAsync(int claimId, int? scopeContractorId, int userId, byte fileTypeId,
            string originalFileName, string blobContainer, string blobName, string contentType, CancellationToken token)
        {
            SqlParameter claimFileIdOut = OutputInt("@ClaimFileId");
            List<SqlParameter> parameters =
            [
                Param("@ClaimId", SqlDbType.Int, claimId),
                Param("@ContractorId", SqlDbType.Int, scopeContractorId),
                Param("@UserId", SqlDbType.Int, userId),
                Param("@FileTypeId", SqlDbType.TinyInt, fileTypeId),
                Param("@OriginalFileName", SqlDbType.NVarChar, originalFileName, 260),
                Param("@BlobContainer", SqlDbType.VarChar, blobContainer, 63),
                Param("@BlobName", SqlDbType.NVarChar, blobName, 400),
                Param("@ContentType", SqlDbType.VarChar, contentType, 100),
                claimFileIdOut,
            ];

            var result = await ExecuteStoredProcedureAsync(_connectionString, Constants.ClaimFileCreate, parameters, token);
            return (result, result == ProcResult.Ok ? (int)claimFileIdOut.Value : 0);
        }

        public async Task<ClaimFile?> GetByIdAsync(int claimFileId, int claimId, int? scopeContractorId, CancellationToken token)
        {
            List<SqlParameter> parameters =
            [
                Param("@ClaimFileId", SqlDbType.Int, claimFileId),
                Param("@ClaimId", SqlDbType.Int, claimId),
                Param("@ContractorId", SqlDbType.Int, scopeContractorId),
            ];

            var rows = await ExecuteStoredProcedureAsync(_connectionString, Constants.ClaimFileGetById, parameters, MapClaimFile, token);
            return rows.FirstOrDefault();
        }

        public Task<ProcResult> MarkUploadedAsync(int claimFileId, int claimId, int? scopeContractorId, int userId, long sizeBytes, CancellationToken token)
        {
            List<SqlParameter> parameters =
            [
                Param("@ClaimFileId", SqlDbType.Int, claimFileId),
                Param("@ClaimId", SqlDbType.Int, claimId),
                Param("@ContractorId", SqlDbType.Int, scopeContractorId),
                Param("@UserId", SqlDbType.Int, userId),
                Param("@SizeBytes", SqlDbType.BigInt, sizeBytes),
            ];

            return ExecuteStoredProcedureAsync(_connectionString, Constants.ClaimFileMarkUploaded, parameters, token);
        }

        public Task<ProcResult> DeleteAsync(int claimFileId, int claimId, int contractorId, int userId, CancellationToken token)
        {
            List<SqlParameter> parameters =
            [
                Param("@ClaimFileId", SqlDbType.Int, claimFileId),
                Param("@ClaimId", SqlDbType.Int, claimId),
                Param("@ContractorId", SqlDbType.Int, contractorId),
                Param("@UserId", SqlDbType.Int, userId),
            ];

            return ExecuteStoredProcedureAsync(_connectionString, Constants.ClaimFileDelete, parameters, token);
        }

        private static ClaimFile MapClaimFile(SqlDataReader r) => new()
        {
            ClaimFileId = r.ReadValue<int>("ClaimFileId"),
            ClaimId = r.ReadValue<int>("ClaimId"),
            FileTypeId = r.ReadValue<byte>("FileTypeId"),
            OriginalFileName = r.ReadString("OriginalFileName"),
            BlobContainer = r.ReadString("BlobContainer"),
            BlobName = r.ReadString("BlobName"),
            ContentType = r.ReadString("ContentType"),
            SizeBytes = r.ReadValue<long?>("SizeBytes"),
            IsUploaded = r.ReadValue<bool>("IsUploaded"),
        };
    }
}
