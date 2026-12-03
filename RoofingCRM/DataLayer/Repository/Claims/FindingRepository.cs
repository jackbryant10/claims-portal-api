using Microsoft.Data.SqlClient;
using RoofingCRM.DataLayer.Entities.Claims;
using RoofingCRM.DataLayer.Interfaces.Claims;
using System.Data;

using static RoofingCRM.DataLayer.Repository.Utils;

namespace RoofingCRM.DataLayer.Repository.Claims
{
    public class FindingRepository(IConfiguration configuration) : IFindingRepository
    {
        private readonly string _connectionString = GetConnectionString(configuration);

        public async Task<(ProcResult Result, int FindingId)> CreateAsync(int claimId, int userId, FindingFields fields, string source,
            AccessScope scope, CancellationToken token)
        {
            SqlParameter findingIdOut = OutputInt("@FindingId");
            List<SqlParameter> parameters =
            [
                Param("@ClaimId", SqlDbType.Int, claimId),
                Param("@UserId", SqlDbType.Int, userId),
                .. FieldParams(fields),
                Param("@Source", SqlDbType.VarChar, source, 10),
                TeamScopeParam(scope),
                findingIdOut,
            ];

            var result = await ExecuteStoredProcedureAsync(_connectionString, Constants.FindingCreate, parameters, token);
            return (result, result == ProcResult.Ok ? (int)findingIdOut.Value : 0);
        }

        public Task<ProcResult> UpdateAsync(int findingId, int claimId, int userId, FindingFields fields, int? sortOrder,
            AccessScope scope, CancellationToken token)
        {
            List<SqlParameter> parameters =
            [
                Param("@FindingId", SqlDbType.Int, findingId),
                Param("@ClaimId", SqlDbType.Int, claimId),
                Param("@UserId", SqlDbType.Int, userId),
                .. FieldParams(fields),
                Param("@SortOrder", SqlDbType.Int, sortOrder),
                TeamScopeParam(scope),
            ];

            return ExecuteStoredProcedureAsync(_connectionString, Constants.FindingUpdate, parameters, token);
        }

        public Task<ProcResult> DeleteAsync(int findingId, int claimId, int userId, AccessScope scope, CancellationToken token)
        {
            List<SqlParameter> parameters =
            [
                Param("@FindingId", SqlDbType.Int, findingId),
                Param("@ClaimId", SqlDbType.Int, claimId),
                Param("@UserId", SqlDbType.Int, userId),
                TeamScopeParam(scope),
            ];

            return ExecuteStoredProcedureAsync(_connectionString, Constants.FindingDelete, parameters, token);
        }

        private static List<SqlParameter> FieldParams(FindingFields f) =>
        [
            Param("@Description", SqlDbType.NVarChar, f.Description, 1000),
            Param("@Amount", f.Amount, 12, 2),
            Param("@ItemType", SqlDbType.VarChar, f.ItemType, 20),
            Param("@ExistingQty", f.ExistingQty, 12, 2),
            Param("@CorrectedQty", f.CorrectedQty, 12, 2),
            Param("@Unit", SqlDbType.NVarChar, f.Unit, 20),
            Param("@UnitPrice", f.UnitPrice, 12, 2),
            Param("@Priority", SqlDbType.TinyInt, f.Priority),
            Param("@Evidence", SqlDbType.NVarChar, f.Evidence, 2000),
            Param("@VerifyNote", SqlDbType.NVarChar, f.VerifyNote, 1000),
        ];
    }
}
