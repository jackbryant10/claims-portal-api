using Microsoft.Data.SqlClient;
using RoofingCRM.DataLayer.Entities.Contractors;
using RoofingCRM.DataLayer.Interfaces.Contractors;
using System.Data;

using static RoofingCRM.DataLayer.Repository.Utils;

namespace RoofingCRM.DataLayer.Repository.Contractors
{
    public class ContractorRepository(IConfiguration configuration) : IContractorRepository
    {
        private readonly string _connectionString = GetConnectionString(configuration);

        public Task<List<Contractor>> GetAllAsync(bool includeInactive, AccessScope scope, CancellationToken token)
        {
            List<SqlParameter> parameters =
            [
                Param("@IncludeInactive", SqlDbType.Bit, includeInactive),
                TeamScopeParam(scope),
            ];

            return ExecuteStoredProcedureAsync(_connectionString, Constants.ContractorGetAll, parameters, MapContractor, token);
        }

        public async Task<Contractor?> GetByIdAsync(int contractorId, AccessScope scope, CancellationToken token)
        {
            List<SqlParameter> parameters =
            [
                Param("@ContractorId", SqlDbType.Int, contractorId),
                TeamScopeParam(scope),
            ];

            var rows = await ExecuteStoredProcedureAsync(_connectionString, Constants.ContractorGetById, parameters, MapContractor, token);
            return rows.FirstOrDefault();
        }

        public async Task<(ProcResult Result, int ContractorId)> CreateAsync(string name, string? email, string? phone,
            int? accountManagerUserId, CancellationToken token)
        {
            SqlParameter contractorIdOut = OutputInt("@ContractorId");
            List<SqlParameter> parameters =
            [
                Param("@Name", SqlDbType.NVarChar, name, 200),
                Param("@Email", SqlDbType.NVarChar, email, 256),
                Param("@Phone", SqlDbType.VarChar, phone, 30),
                Param("@AccountManagerUserId", SqlDbType.Int, accountManagerUserId),
                contractorIdOut,
            ];

            var result = await ExecuteStoredProcedureAsync(_connectionString, Constants.ContractorCreate, parameters, token);
            return (result, result == ProcResult.Ok ? (int)contractorIdOut.Value : 0);
        }

        public Task<ProcResult> UpdateAsync(int contractorId, string name, string? email, string? phone, bool isActive, CancellationToken token)
        {
            List<SqlParameter> parameters =
            [
                Param("@ContractorId", SqlDbType.Int, contractorId),
                Param("@Name", SqlDbType.NVarChar, name, 200),
                Param("@Email", SqlDbType.NVarChar, email, 256),
                Param("@Phone", SqlDbType.VarChar, phone, 30),
                Param("@IsActive", SqlDbType.Bit, isActive),
            ];

            return ExecuteStoredProcedureAsync(_connectionString, Constants.ContractorUpdate, parameters, token);
        }

        public Task<ProcResult> SetAccountManagerAsync(int contractorId, int? accountManagerUserId, int userId, CancellationToken token)
        {
            List<SqlParameter> parameters =
            [
                Param("@ContractorId", SqlDbType.Int, contractorId),
                Param("@AccountManagerUserId", SqlDbType.Int, accountManagerUserId),
                Param("@UserId", SqlDbType.Int, userId),
            ];

            return ExecuteStoredProcedureAsync(_connectionString, Constants.ContractorSetAccountManager, parameters, token);
        }

        private static Contractor MapContractor(SqlDataReader r) => new()
        {
            ContractorId = r.ReadValue<int>("ContractorId"),
            Name = r.ReadString("Name"),
            Email = r.ReadValue<string?>("Email"),
            Phone = r.ReadValue<string?>("Phone"),
            IsActive = r.ReadValue<bool>("IsActive"),
            CreatedAt = r.ReadValue<DateTime>("CreatedAt"),
            AccountManagerUserId = r.ReadValue<int?>("AccountManagerUserId"),
            AccountManagerName = r.ReadValue<string?>("AccountManagerName"),
            AccountManagerEmail = r.ReadValue<string?>("AccountManagerEmail"),
            UserCount = r.ReadValue<int>("UserCount"),
            ClaimCount = r.ReadValue<int>("ClaimCount"),
        };
    }
}
