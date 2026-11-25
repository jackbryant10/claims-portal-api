using Microsoft.Data.SqlClient;
using RoofingCRM.DataLayer.Entities.Users;
using RoofingCRM.DataLayer.Interfaces.Users;
using System.Data;

using static RoofingCRM.DataLayer.Repository.Utils;

namespace RoofingCRM.DataLayer.Repository.Users
{
    public class AppUserRepository(IConfiguration configuration) : IAppUserRepository
    {
        private readonly string _connectionString = GetConnectionString(configuration);

        public async Task<(ProcResult Result, int UserId)> UpsertAsync(string authId, string? email, string? displayName, string role,
            int? contractorId, CancellationToken token)
        {
            SqlParameter userIdOut = OutputInt("@UserId");
            List<SqlParameter> parameters =
            [
                Param("@AuthId", SqlDbType.VarChar, authId, 100),
                Param("@Email", SqlDbType.NVarChar, email, 256),
                Param("@DisplayName", SqlDbType.NVarChar, displayName, 200),
                Param("@Role", SqlDbType.VarChar, role, 20),
                Param("@ContractorId", SqlDbType.Int, contractorId),
                userIdOut,
            ];

            var result = await ExecuteStoredProcedureAsync(_connectionString, Constants.AppUserUpsert, parameters, token);
            return (result, result == ProcResult.Ok ? (int)userIdOut.Value : 0);
        }

        public Task<List<TeamUser>> GetTeamAsync(CancellationToken token) =>
            ExecuteStoredProcedureAsync(_connectionString, Constants.AppUserGetTeam, [], MapTeamUser, token);

        private static TeamUser MapTeamUser(SqlDataReader r) => new()
        {
            UserId = r.ReadValue<int>("UserId"),
            Email = r.ReadValue<string?>("Email"),
            DisplayName = r.ReadValue<string?>("DisplayName"),
            Role = r.ReadString("Role"),
        };
    }
}
