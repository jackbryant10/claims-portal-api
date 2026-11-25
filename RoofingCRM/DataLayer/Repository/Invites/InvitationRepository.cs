using Microsoft.Data.SqlClient;
using RoofingCRM.DataLayer.Entities.Invites;
using RoofingCRM.DataLayer.Interfaces.Invites;
using System.Data;

using static RoofingCRM.DataLayer.Repository.Utils;

namespace RoofingCRM.DataLayer.Repository.Invites
{
    public class InvitationRepository(IConfiguration configuration) : IInvitationRepository
    {
        private readonly string _connectionString = GetConnectionString(configuration);

        public async Task<(ProcResult Result, int InvitationId)> CreateAsync(NewInvitation invite, AccessScope scope, CancellationToken token)
        {
            SqlParameter invitationIdOut = OutputInt("@InvitationId");
            List<SqlParameter> parameters =
            [
                Param("@Email", SqlDbType.NVarChar, invite.Email, 256),
                Param("@Name", SqlDbType.NVarChar, invite.Name, 200),
                Param("@Role", SqlDbType.VarChar, invite.Role, 20),
                Param("@ContractorId", SqlDbType.Int, invite.ContractorId),
                Param("@CompanyName", SqlDbType.NVarChar, invite.CompanyName, 200),
                Param("@AccountManagerUserId", SqlDbType.Int, invite.AccountManagerUserId),
                Param("@InvitedByUserId", SqlDbType.Int, invite.InvitedByUserId),
                TokenHashParam(invite.TokenHash),
                Param("@ExpiresAt", SqlDbType.DateTime2, invite.ExpiresAt),
                TeamScopeParam(scope),
                invitationIdOut,
                OutputInt("@NewContractorId"),
            ];

            var result = await ExecuteStoredProcedureAsync(_connectionString, Constants.InvitationCreate, parameters, token);
            return (result, result == ProcResult.Ok ? (int)invitationIdOut.Value : 0);
        }

        public Task<List<Invitation>> GetOpenAsync(AccessScope scope, CancellationToken token) =>
            ExecuteStoredProcedureAsync(_connectionString, Constants.InvitationGetOpen, [TeamScopeParam(scope)], MapInvitation, token);

        public async Task<Invitation?> GetByIdAsync(int invitationId, AccessScope scope, CancellationToken token)
        {
            List<SqlParameter> parameters =
            [
                Param("@InvitationId", SqlDbType.Int, invitationId),
                TeamScopeParam(scope),
            ];

            var rows = await ExecuteStoredProcedureAsync(_connectionString, Constants.InvitationGetById, parameters, MapInvitation, token);
            return rows.FirstOrDefault();
        }

        public async Task<Invitation?> GetUsableByTokenAsync(byte[] tokenHash, CancellationToken token)
        {
            var rows = await ExecuteStoredProcedureAsync(_connectionString, Constants.InvitationGetUsableByToken,
                [TokenHashParam(tokenHash)], MapInvitation, token);
            return rows.FirstOrDefault();
        }

        public Task<ProcResult> RefreshAsync(int invitationId, byte[] tokenHash, DateTime expiresAt, AccessScope scope, CancellationToken token)
        {
            List<SqlParameter> parameters =
            [
                Param("@InvitationId", SqlDbType.Int, invitationId),
                TokenHashParam(tokenHash),
                Param("@ExpiresAt", SqlDbType.DateTime2, expiresAt),
                TeamScopeParam(scope),
            ];

            return ExecuteStoredProcedureAsync(_connectionString, Constants.InvitationRefresh, parameters, token);
        }

        public Task<ProcResult> RevokeAsync(int invitationId, int userId, AccessScope scope, CancellationToken token)
        {
            List<SqlParameter> parameters =
            [
                Param("@InvitationId", SqlDbType.Int, invitationId),
                Param("@UserId", SqlDbType.Int, userId),
                TeamScopeParam(scope),
            ];

            return ExecuteStoredProcedureAsync(_connectionString, Constants.InvitationRevoke, parameters, token);
        }

        public Task<ProcResult> ClaimAsync(int invitationId, string authId, CancellationToken token) =>
            ExecuteStoredProcedureAsync(_connectionString, Constants.InvitationClaim, ClaimParams(invitationId, authId), token);

        public Task ReleaseAsync(int invitationId, string authId, CancellationToken token) =>
            ExecuteStoredProcedureAsync(_connectionString, Constants.InvitationRelease, ClaimParams(invitationId, authId), token);

        private static List<SqlParameter> ClaimParams(int invitationId, string authId) =>
        [
            Param("@InvitationId", SqlDbType.Int, invitationId),
            Param("@AuthId", SqlDbType.VarChar, authId, 100),
        ];

        private static SqlParameter TokenHashParam(byte[] tokenHash) => Param("@TokenHash", SqlDbType.Binary, tokenHash, 32);

        private static Invitation MapInvitation(SqlDataReader r) => new()
        {
            InvitationId = r.ReadValue<int>("InvitationId"),
            Email = r.ReadString("Email"),
            Name = r.ReadValue<string?>("Name"),
            Role = r.ReadString("Role"),
            ContractorId = r.ReadValue<int?>("ContractorId"),
            ContractorName = r.ReadValue<string?>("ContractorName"),
            InvitedByName = r.ReadValue<string?>("InvitedByName"),
            CreatedAt = r.ReadValue<DateTime>("CreatedAt"),
            ExpiresAt = r.ReadValue<DateTime>("ExpiresAt"),
            IsExpired = r.ReadValue<bool>("IsExpired"),
        };
    }
}
