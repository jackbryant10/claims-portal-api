using Microsoft.Data.SqlClient;
using RoofingCRM.DataLayer.Interfaces.Claims;
using System.Data;

using static RoofingCRM.DataLayer.Repository.Utils;

namespace RoofingCRM.DataLayer.Repository.Claims
{
    public class ClaimLinkRepository(IConfiguration configuration) : IClaimLinkRepository
    {
        private readonly string _connectionString = GetConnectionString(configuration);

        public async Task<(ProcResult Result, int ClaimLinkId)> CreateAsync(int claimId, int contractorId, int userId, string url,
            string? label, CancellationToken token)
        {
            SqlParameter claimLinkIdOut = OutputInt("@ClaimLinkId");
            List<SqlParameter> parameters =
            [
                Param("@ClaimId", SqlDbType.Int, claimId),
                Param("@ContractorId", SqlDbType.Int, contractorId),
                Param("@UserId", SqlDbType.Int, userId),
                Param("@Url", SqlDbType.NVarChar, url, 2000),
                Param("@Label", SqlDbType.NVarChar, label, 200),
                claimLinkIdOut,
            ];

            var result = await ExecuteStoredProcedureAsync(_connectionString, Constants.ClaimLinkCreate, parameters, token);
            return (result, result == ProcResult.Ok ? (int)claimLinkIdOut.Value : 0);
        }

        public Task<ProcResult> DeleteAsync(int claimLinkId, int claimId, int contractorId, int userId, CancellationToken token)
        {
            List<SqlParameter> parameters =
            [
                Param("@ClaimLinkId", SqlDbType.Int, claimLinkId),
                Param("@ClaimId", SqlDbType.Int, claimId),
                Param("@ContractorId", SqlDbType.Int, contractorId),
                Param("@UserId", SqlDbType.Int, userId),
            ];

            return ExecuteStoredProcedureAsync(_connectionString, Constants.ClaimLinkDelete, parameters, token);
        }
    }
}
