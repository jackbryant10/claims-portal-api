using Microsoft.Data.SqlClient;
using RoofingCRM.DataLayer.Entities.Claims;
using RoofingCRM.DataLayer.Interfaces.Claims;
using System.Data;

using static RoofingCRM.DataLayer.Repository.Utils;

namespace RoofingCRM.DataLayer.Repository.Claims
{
    /// <summary>Claim-level procs (contractor, team and shared).</summary>
    public class ClaimRepository(IConfiguration configuration) : IClaimRepository
    {
        private readonly string _connectionString = GetConnectionString(configuration);

        // ---------- reads ----------

        public Task<List<ContractorClaimListItem>> GetListForContractorAsync(int contractorId, CancellationToken token)
        {
            List<SqlParameter> parameters =
            [
                Param("@ContractorId", SqlDbType.Int, contractorId),
            ];

            return ExecuteStoredProcedureAsync(_connectionString, Constants.ClaimGetListForContractor, parameters, MapContractorListItem, token);
        }

        public Task<List<TeamClaimListItem>> GetListForTeamAsync(TeamClaimFilter filter, AccessScope scope, CancellationToken token)
        {
            List<SqlParameter> parameters =
            [
                Param("@StatusId", SqlDbType.TinyInt, filter.StatusId),
                Param("@AssignedToUserId", SqlDbType.Int, filter.AssignedToUserId),
                Param("@ContractorId", SqlDbType.Int, filter.ContractorId),   // a filter here, not a scope
                Param("@Search", SqlDbType.NVarChar, filter.Search, 100),
                TeamScopeParam(scope),
            ];

            return ExecuteStoredProcedureAsync(_connectionString, Constants.ClaimGetListForTeam, parameters, MapTeamListItem, token);
        }

        public async Task<ClaimDetail?> GetByIdAsync(int claimId, AccessScope scope, CancellationToken token)
        {
            List<SqlParameter> parameters =
            [
                Param("@ClaimId", SqlDbType.Int, claimId),
                .. ScopeParams(scope),
            ];

            await using SqlConnection conn = new(_connectionString);
            await conn.OpenAsync(token);
            await using SqlCommand cmd = CreateCommand(conn, Constants.ClaimGetById, parameters);
            await using SqlDataReader reader = await cmd.ExecuteReaderAsync(token);

            // The proc RETURNs 1 before selecting anything when the claim is missing or not visible.
            if (reader.FieldCount == 0)
            {
                return null;
            }

            var headers = await ReadAllAsync(reader, MapHeader, token);
            await reader.NextResultAsync(token);
            var files = await ReadAllAsync(reader, MapFileItem, token);
            await reader.NextResultAsync(token);
            var findings = await ReadAllAsync(reader, MapFinding, token);
            await reader.NextResultAsync(token);
            var events = await ReadAllAsync(reader, MapEvent, token);
            await reader.NextResultAsync(token);
            var links = await ReadAllAsync(reader, MapLink, token);

            return new ClaimDetail
            {
                Claim = headers.Single(),
                Files = files,
                Findings = findings,
                Events = events,
                Links = links,
            };
        }

        public async Task<ClaimHeader?> GetHeaderForSystemAsync(int claimId, CancellationToken token) =>
            (await GetByIdAsync(claimId, AccessScope.Unrestricted, token))?.Claim;

        // ---------- contractor actions ----------

        public async Task<(ProcResult Result, int ClaimId)> CreateAsync(int contractorId, int userId, string homeownerName, string claimNumber,
            string? insuranceCarrier, string? propertyAddress, CancellationToken token)
        {
            SqlParameter claimIdOut = OutputInt("@ClaimId");
            List<SqlParameter> parameters =
            [
                Param("@ContractorId", SqlDbType.Int, contractorId),
                Param("@UserId", SqlDbType.Int, userId),
                .. DetailParams(homeownerName, claimNumber, insuranceCarrier, propertyAddress),
                claimIdOut,
            ];

            var result = await ExecuteStoredProcedureAsync(_connectionString, Constants.ClaimCreate, parameters, token);
            return (result, result == ProcResult.Ok ? (int)claimIdOut.Value : 0);
        }

        public Task<ProcResult> UpdateDetailsAsync(int claimId, int contractorId, string homeownerName, string claimNumber,
            string? insuranceCarrier, string? propertyAddress, CancellationToken token)
        {
            List<SqlParameter> parameters =
            [
                Param("@ClaimId", SqlDbType.Int, claimId),
                Param("@ContractorId", SqlDbType.Int, contractorId),
                .. DetailParams(homeownerName, claimNumber, insuranceCarrier, propertyAddress),
            ];

            return ExecuteStoredProcedureAsync(_connectionString, Constants.ClaimUpdateDetails, parameters, token);
        }

        public Task<ProcResult> SubmitAsync(int claimId, int contractorId, int userId, CancellationToken token)
        {
            List<SqlParameter> parameters =
            [
                Param("@ClaimId", SqlDbType.Int, claimId),
                Param("@ContractorId", SqlDbType.Int, contractorId),
                Param("@UserId", SqlDbType.Int, userId),
            ];

            return ExecuteStoredProcedureAsync(_connectionString, Constants.ClaimSubmit, parameters, token);
        }

        public Task<ProcResult> ProvideInfoAsync(int claimId, int contractorId, int userId, string? message, CancellationToken token)
        {
            List<SqlParameter> parameters =
            [
                Param("@ClaimId", SqlDbType.Int, claimId),
                Param("@ContractorId", SqlDbType.Int, contractorId),
                Param("@UserId", SqlDbType.Int, userId),
                Param("@Message", SqlDbType.NVarChar, message, 2000),
            ];

            return ExecuteStoredProcedureAsync(_connectionString, Constants.ClaimProvideInfo, parameters, token);
        }

        public Task<ProcResult> DeleteDraftAsync(int claimId, int contractorId, CancellationToken token)
        {
            List<SqlParameter> parameters =
            [
                Param("@ClaimId", SqlDbType.Int, claimId),
                Param("@ContractorId", SqlDbType.Int, contractorId),
            ];

            return ExecuteStoredProcedureAsync(_connectionString, Constants.ClaimDeleteDraft, parameters, token);
        }

        // ---------- team actions ----------

        public Task<ProcResult> AssignAsync(int claimId, int? assignedToUserId, int userId, AccessScope scope, CancellationToken token)
        {
            List<SqlParameter> parameters =
            [
                Param("@ClaimId", SqlDbType.Int, claimId),
                Param("@AssignedToUserId", SqlDbType.Int, assignedToUserId),
                Param("@UserId", SqlDbType.Int, userId),
                TeamScopeParam(scope),
            ];

            return ExecuteStoredProcedureAsync(_connectionString, Constants.ClaimAssign, parameters, token);
        }

        public Task<ProcResult> RequestInfoAsync(int claimId, int userId, string message, AccessScope scope, CancellationToken token)
        {
            List<SqlParameter> parameters =
            [
                Param("@ClaimId", SqlDbType.Int, claimId),
                Param("@UserId", SqlDbType.Int, userId),
                Param("@Message", SqlDbType.NVarChar, message, 2000),
                TeamScopeParam(scope),
            ];

            return ExecuteStoredProcedureAsync(_connectionString, Constants.ClaimRequestInfo, parameters, token);
        }

        public Task<ProcResult> SendFindingsAsync(int claimId, int userId, AccessScope scope, CancellationToken token)
        {
            List<SqlParameter> parameters =
            [
                Param("@ClaimId", SqlDbType.Int, claimId),
                Param("@UserId", SqlDbType.Int, userId),
                TeamScopeParam(scope),
            ];

            return ExecuteStoredProcedureAsync(_connectionString, Constants.ClaimSendFindings, parameters, token);
        }

        // ---------- history ----------

        public Task<ProcResult> CreateEventAsync(int claimId, string eventType, string? message, bool isInternal, int? actorUserId, CancellationToken token)
        {
            List<SqlParameter> parameters =
            [
                Param("@ClaimId", SqlDbType.Int, claimId),
                Param("@EventType", SqlDbType.VarChar, eventType, 30),
                Param("@Message", SqlDbType.NVarChar, message, 2000),
                Param("@IsInternal", SqlDbType.Bit, isInternal),
                Param("@ActorUserId", SqlDbType.Int, actorUserId),
            ];

            return ExecuteStoredProcedureAsync(_connectionString, Constants.ClaimEventCreate, parameters, token);
        }

        // ---------- helpers ----------

        private static List<SqlParameter> DetailParams(string homeownerName, string claimNumber, string? insuranceCarrier, string? propertyAddress) =>
        [
            Param("@HomeownerName", SqlDbType.NVarChar, homeownerName, 200),
            Param("@ClaimNumber", SqlDbType.NVarChar, claimNumber, 50),
            Param("@InsuranceCarrier", SqlDbType.NVarChar, insuranceCarrier, 150),
            Param("@PropertyAddress", SqlDbType.NVarChar, propertyAddress, 300),
        ];

        private static ContractorClaimListItem MapContractorListItem(SqlDataReader r) => new()
        {
            ClaimId = r.ReadValue<int>("ClaimId"),
            HomeownerName = r.ReadString("HomeownerName"),
            ClaimNumber = r.ReadString("ClaimNumber"),
            InsuranceCarrier = r.ReadValue<string?>("InsuranceCarrier"),
            StatusId = r.ReadValue<byte>("StatusId"),
            StatusCode = r.ReadString("StatusCode"),
            StatusName = r.ReadString("StatusName"),
            CreatedAt = r.ReadValue<DateTime>("CreatedAt"),
            SubmittedAt = r.ReadValue<DateTime?>("SubmittedAt"),
            FindingsSentAt = r.ReadValue<DateTime?>("FindingsSentAt"),
            LastUpdatedAt = r.ReadValue<DateTime>("LastUpdatedAt"),
            SubmittedByName = r.ReadValue<string?>("SubmittedByName"),
            TotalSavings = r.ReadValue<decimal?>("TotalSavings"),
        };

        private static TeamClaimListItem MapTeamListItem(SqlDataReader r) => new()
        {
            ClaimId = r.ReadValue<int>("ClaimId"),
            ContractorId = r.ReadValue<int>("ContractorId"),
            ContractorName = r.ReadString("ContractorName"),
            HomeownerName = r.ReadString("HomeownerName"),
            ClaimNumber = r.ReadString("ClaimNumber"),
            InsuranceCarrier = r.ReadValue<string?>("InsuranceCarrier"),
            StatusId = r.ReadValue<byte>("StatusId"),
            StatusCode = r.ReadString("StatusCode"),
            StatusName = r.ReadString("StatusName"),
            AssignedToUserId = r.ReadValue<int?>("AssignedToUserId"),
            AssignedToName = r.ReadValue<string?>("AssignedToName"),
            SubmittedAt = r.ReadValue<DateTime?>("SubmittedAt"),
            LastUpdatedAt = r.ReadValue<DateTime>("LastUpdatedAt"),
            PhotoCount = r.ReadValue<int>("PhotoCount"),
            FindingCount = r.ReadValue<int>("FindingCount"),
            TotalSavings = r.ReadValue<decimal?>("TotalSavings"),
        };

        private static ClaimHeader MapHeader(SqlDataReader r) => new()
        {
            ClaimId = r.ReadValue<int>("ClaimId"),
            ContractorId = r.ReadValue<int>("ContractorId"),
            ContractorName = r.ReadString("ContractorName"),
            HomeownerName = r.ReadString("HomeownerName"),
            ClaimNumber = r.ReadString("ClaimNumber"),
            InsuranceCarrier = r.ReadValue<string?>("InsuranceCarrier"),
            PropertyAddress = r.ReadValue<string?>("PropertyAddress"),
            StatusId = r.ReadValue<byte>("StatusId"),
            StatusCode = r.ReadString("StatusCode"),
            StatusName = r.ReadString("StatusName"),
            SubmittedByUserId = r.ReadValue<int>("SubmittedByUserId"),
            SubmittedByName = r.ReadValue<string?>("SubmittedByName"),
            AssignedToUserId = r.ReadValue<int?>("AssignedToUserId"),
            AssignedToName = r.ReadValue<string?>("AssignedToName"),
            CreatedAt = r.ReadValue<DateTime>("CreatedAt"),
            SubmittedAt = r.ReadValue<DateTime?>("SubmittedAt"),
            FindingsSentAt = r.ReadValue<DateTime?>("FindingsSentAt"),
            LastUpdatedAt = r.ReadValue<DateTime>("LastUpdatedAt"),
            TotalSavings = r.ReadValue<decimal?>("TotalSavings"),
        };

        private static ClaimFileItem MapFileItem(SqlDataReader r) => new()
        {
            ClaimFileId = r.ReadValue<int>("ClaimFileId"),
            FileTypeId = r.ReadValue<byte>("FileTypeId"),
            FileTypeCode = r.ReadString("FileTypeCode"),
            OriginalFileName = r.ReadString("OriginalFileName"),
            ContentType = r.ReadString("ContentType"),
            SizeBytes = r.ReadValue<long?>("SizeBytes"),
            UploadedAt = r.ReadValue<DateTime?>("UploadedAt"),
            UploadedByName = r.ReadValue<string?>("UploadedByName"),
        };

        private static Finding MapFinding(SqlDataReader r) => new()
        {
            FindingId = r.ReadValue<int>("FindingId"),
            Description = r.ReadString("Description"),
            Amount = r.ReadValue<decimal?>("Amount"),
            ItemType = r.ReadValue<string?>("ItemType"),
            ExistingQty = r.ReadValue<decimal?>("ExistingQty"),
            CorrectedQty = r.ReadValue<decimal?>("CorrectedQty"),
            Unit = r.ReadValue<string?>("Unit"),
            UnitPrice = r.ReadValue<decimal?>("UnitPrice"),
            Priority = r.ReadValue<byte?>("Priority"),
            Evidence = r.ReadValue<string?>("Evidence"),
            VerifyNote = r.ReadValue<string?>("VerifyNote"),
            Source = r.ReadString("Source"),
            SortOrder = r.ReadValue<int>("SortOrder"),
            CreatedAt = r.ReadValue<DateTime>("CreatedAt"),
            CreatedByName = r.ReadValue<string?>("CreatedByName"),
        };

        private static ClaimEvent MapEvent(SqlDataReader r) => new()
        {
            ClaimEventId = r.ReadValue<long>("ClaimEventId"),
            EventType = r.ReadString("EventType"),
            FromStatusId = r.ReadValue<byte?>("FromStatusId"),
            ToStatusId = r.ReadValue<byte?>("ToStatusId"),
            Message = r.ReadValue<string?>("Message"),
            IsInternal = r.ReadValue<bool>("IsInternal"),
            CreatedAt = r.ReadValue<DateTime>("CreatedAt"),
            ActorName = r.ReadValue<string?>("ActorName"),
        };

        private static ClaimLinkItem MapLink(SqlDataReader r) => new()
        {
            ClaimLinkId = r.ReadValue<int>("ClaimLinkId"),
            Url = r.ReadString("Url"),
            Label = r.ReadValue<string?>("Label"),
            CreatedAt = r.ReadValue<DateTime>("CreatedAt"),
            AddedByName = r.ReadValue<string?>("AddedByName"),
        };
    }
}
