using Microsoft.Data.SqlClient;
using System.Data;
using System.Globalization;

namespace RoofingCRM.DataLayer.Repository
{
    /// <summary>
    /// ADO.NET helpers shared by the repositories. Every proc reports its outcome through RETURN,
    /// so <see cref="ExecuteStoredProcedureAsync"/> reads the return value and hands it back as a
    /// <see cref="ProcResult"/>. Procs manage their own transactions: never wrap these calls in an
    /// outer one.
    /// </summary>
    public static class Utils
    {
        private const string ReturnValueName = "@ReturnValue";

        /// <summary>Fails at startup rather than on the first query.</summary>
        public static string GetConnectionString(IConfiguration configuration) =>
            configuration.GetConnectionString(Constants.SQLConnectionConfigurationKey)
                ?? throw new InvalidOperationException(
                    $"ConnectionStrings:{Constants.SQLConnectionConfigurationKey} is not configured. See README.md.");

        public static SqlParameter Param(string name, SqlDbType type, object? value) =>
            new(name, type) { Value = value ?? DBNull.Value };

        /// <param name="size">-1 for a MAX column.</param>
        public static SqlParameter Param(string name, SqlDbType type, object? value, int size) =>
            new(name, type, size) { Value = value ?? DBNull.Value };

        /// <param name="precision">DECIMAL(precision, scale).</param>
        public static SqlParameter Param(string name, decimal? value, byte precision, byte scale) =>
            new(name, SqlDbType.Decimal) { Precision = precision, Scale = scale, Value = (object?)value ?? DBNull.Value };

        public static SqlParameter OutputInt(string name) =>
            new(name, SqlDbType.Int) { Direction = ParameterDirection.Output };

        /// <summary>@ContractorId and @TeamScopeUserId, for procs both contractors and the team reach.</summary>
        public static SqlParameter[] ScopeParams(AccessScope scope) =>
        [
            Param("@ContractorId", SqlDbType.Int, scope.ContractorId),
            Param("@TeamScopeUserId", SqlDbType.Int, scope.TeamScopeUserId),
        ];

        /// <summary>
        /// @TeamScopeUserId, for team-only procs. A contractor scope here means a policy is missing on
        /// the endpoint, so fail loudly rather than run the proc with the team's wider view.
        /// </summary>
        public static SqlParameter TeamScopeParam(AccessScope scope) => scope.IsContractor
            ? throw new InvalidOperationException("A contractor scope reached a team-only proc. Check the endpoint's policy.")
            : Param("@TeamScopeUserId", SqlDbType.Int, scope.TeamScopeUserId);

        /// <summary>
        /// Runs a proc that returns no rows and gives back its RETURN code. Output parameters are
        /// read back from the <see cref="SqlParameter"/> objects the caller passed in.
        /// </summary>
        public static async Task<ProcResult> ExecuteStoredProcedureAsync(
            string connectionString,
            string storedProcedure,
            List<SqlParameter> parameters,
            CancellationToken token)
        {
            SqlParameter returnValue = new(ReturnValueName, SqlDbType.Int) { Direction = ParameterDirection.ReturnValue };

            await using SqlConnection conn = new(connectionString);
            await conn.OpenAsync(token);
            await using SqlCommand cmd = CreateCommand(conn, storedProcedure, parameters);
            cmd.Parameters.Add(returnValue);
            await cmd.ExecuteNonQueryAsync(token);

            return (ProcResult)(int)returnValue.Value;
        }

        /// <summary>Runs a proc that returns one result set and maps every row.</summary>
        public static async Task<List<T>> ExecuteStoredProcedureAsync<T>(
            string connectionString,
            string storedProcedure,
            List<SqlParameter> parameters,
            Func<SqlDataReader, T> mapper,
            CancellationToken token)
        {
            await using SqlConnection conn = new(connectionString);
            await conn.OpenAsync(token);
            await using SqlCommand cmd = CreateCommand(conn, storedProcedure, parameters);
            await using SqlDataReader reader = await cmd.ExecuteReaderAsync(token);

            return await ReadAllAsync(reader, mapper, token);
        }

        /// <summary>Maps every row of the reader's current result set.</summary>
        public static async Task<List<T>> ReadAllAsync<T>(SqlDataReader reader, Func<SqlDataReader, T> mapper, CancellationToken token)
        {
            List<T> results = [];
            while (await reader.ReadAsync(token))
            {
                results.Add(mapper(reader));
            }

            return results;
        }

        public static SqlCommand CreateCommand(SqlConnection conn, string storedProcedure, List<SqlParameter> parameters)
        {
            SqlCommand cmd = new(storedProcedure, conn)
            {
                CommandType = CommandType.StoredProcedure,
                CommandTimeout = Constants.SQLCommandTimeOut,
            };
            cmd.Parameters.AddRange(parameters.ToArray());
            return cmd;
        }

        // ---------- reading columns ----------

        /// <summary>
        /// Reads a column by name, converting to <typeparamref name="T"/>. DBNull and a column the
        /// proc did not select both give default(T), so one mapper can serve procs that return
        /// slightly different column sets.
        /// </summary>
        public static T ReadValue<T>(this SqlDataReader reader, string column)
        {
            int ordinal = FindOrdinal(reader, column);
            if (ordinal < 0 || reader.IsDBNull(ordinal))
            {
                return default!;
            }

            object value = reader.GetValue(ordinal);
            if (value is T typed)
            {
                return typed;
            }

            Type target = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
            return (T)Convert.ChangeType(value, target, CultureInfo.InvariantCulture);
        }

        /// <summary>A NOT NULL string column. Empty string when absent.</summary>
        public static string ReadString(this SqlDataReader reader, string column) =>
            reader.ReadValue<string?>(column) ?? "";

        private static int FindOrdinal(SqlDataReader reader, string column)
        {
            for (int i = 0; i < reader.FieldCount; i++)
            {
                if (string.Equals(reader.GetName(i), column, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
