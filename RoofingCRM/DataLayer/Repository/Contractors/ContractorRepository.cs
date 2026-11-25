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

        public Task<List<Contractor>> GetAllAsync(bool includeInactive, CancellationToken token)
        {
            List<SqlParameter> parameters =
            [
                Param("@IncludeInactive", SqlDbType.Bit, includeInactive),
            ];

            return ExecuteStoredProcedureAsync(_connectionString, Constants.ContractorGetAll, parameters, MapContractor, token);
        }

        public async Task<Contractor?> GetByIdAsync(int contractorId, CancellationToken token)
        {
            List<SqlParameter> parameters =
            [
                Param("@ContractorId", SqlDbType.Int, contractorId),
            ];

            var rows = await ExecuteStoredProcedureAsync(_connectionString, Constants.ContractorGetById, parameters, MapContractor, token);
            return rows.FirstOrDefault();
        }

        public async Task<(ProcResult Result, int ContractorId)> CreateAsync(string name, string? email, string? phone, CancellationToken token)
        {
            SqlParameter contractorIdOut = OutputInt("@ContractorId");
            List<SqlParameter> parameters =
            [
                Param("@Name", SqlDbType.NVarChar, name, 200),
                Param("@Email", SqlDbType.NVarChar, email, 256),
                Param("@Phone", SqlDbType.VarChar, phone, 30),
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

        private static Contractor MapContractor(SqlDataReader r) => new()
        {
            ContractorId = r.ReadValue<int>("ContractorId"),
            Name = r.ReadString("Name"),
            Email = r.ReadValue<string?>("Email"),
            Phone = r.ReadValue<string?>("Phone"),
            IsActive = r.ReadValue<bool>("IsActive"),
            CreatedAt = r.ReadValue<DateTime>("CreatedAt"),
            UserCount = r.ReadValue<int>("UserCount"),
            ClaimCount = r.ReadValue<int>("ClaimCount"),
        };
    }
}
