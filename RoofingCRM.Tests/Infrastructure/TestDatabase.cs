using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace RoofingCRM.Tests.Infrastructure;

/// <summary>
/// A throwaway database on the local SQL Server (docker compose), built from the real scripts in
/// SQL/ so the tests exercise the actual procs. Dropped when the tests finish.
/// <para>
/// Server connection: the ROOFING_TEST_SQL environment variable if set, otherwise
/// ConnectionStrings:SqlServer from RoofingCRM/appsettings.Local.json (the database name in it is
/// replaced, so the local RoofingClaims database is never touched).
/// </para>
/// </summary>
public sealed partial class TestDatabase : IAsyncDisposable
{
    private readonly string _serverConnectionString;

    public string Name { get; } = $"RoofingClaims_Test_{Guid.NewGuid():N}";
    public string ConnectionString { get; }

    private TestDatabase(string serverConnectionString)
    {
        _serverConnectionString = new SqlConnectionStringBuilder(serverConnectionString) { InitialCatalog = "master" }.ConnectionString;
        ConnectionString = new SqlConnectionStringBuilder(serverConnectionString) { InitialCatalog = Name }.ConnectionString;
    }

    public static async Task<TestDatabase> CreateAsync()
    {
        var db = new TestDatabase(FindServerConnectionString());

        await using (var master = new SqlConnection(db._serverConnectionString))
        {
            await master.OpenAsync();
            await Exec(master, $"CREATE DATABASE [{db.Name}]");
        }

        var sql = Path.Combine(RepoRoot(), "SQL");
        var scripts = Directory.GetFiles(Path.Combine(sql, "Tables"), "*.sql").Order()
            .Append(Path.Combine(sql, "Seed", "dbo.Lookups_Seed.sql"))
            .Concat(Directory.GetFiles(Path.Combine(sql, "Procs"), "*.sql").Order());

        await using var conn = await db.OpenAsync();
        foreach (var script in scripts)
        {
            foreach (var batch in GoSeparator().Split(await File.ReadAllTextAsync(script)))
            {
                if (!string.IsNullOrWhiteSpace(batch))
                    await Exec(conn, batch);
            }
        }

        return db;
    }

    public async Task<SqlConnection> OpenAsync()
    {
        var conn = new SqlConnection(ConnectionString);
        await conn.OpenAsync();
        return conn;
    }

    /// <summary>Runs SQL that ends in SELECT of a single int (e.g. SCOPE_IDENTITY()).</summary>
    public async Task<int> ScalarIntAsync(string sql, params (string Name, object? Value)[] args)
    {
        await using var conn = await OpenAsync();
        await using var cmd = new SqlCommand(sql, conn);
        foreach (var (name, value) in args)
            cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return Convert.ToInt32(await cmd.ExecuteScalarAsync());
    }

    public async ValueTask DisposeAsync()
    {
        SqlConnection.ClearAllPools();
        await using var master = new SqlConnection(_serverConnectionString);
        await master.OpenAsync();
        await Exec(master, $"""
            IF DB_ID(N'{Name}') IS NOT NULL
            BEGIN
                ALTER DATABASE [{Name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                DROP DATABASE [{Name}];
            END
            """);
    }

    private static async Task Exec(SqlConnection conn, string sql)
    {
        await using var cmd = new SqlCommand(sql, conn);
        await cmd.ExecuteNonQueryAsync();
    }

    private static string FindServerConnectionString()
    {
        var fromEnv = Environment.GetEnvironmentVariable("ROOFING_TEST_SQL");
        if (!string.IsNullOrWhiteSpace(fromEnv))
            return fromEnv;

        var local = Path.Combine(RepoRoot(), "RoofingCRM", "appsettings.Local.json");
        var fromFile = new ConfigurationBuilder().AddJsonFile(local, optional: true).Build().GetConnectionString("SqlServer");
        return !string.IsNullOrWhiteSpace(fromFile)
            ? fromFile
            : throw new InvalidOperationException(
                "No SQL Server for the integration tests. Start it with `docker compose up -d` and either set " +
                "ROOFING_TEST_SQL or put ConnectionStrings:SqlServer in RoofingCRM/appsettings.Local.json (see README).");
    }

    /// <summary>The repository folder, recorded at build time (see RoofingCRM.Tests.csproj).</summary>
    internal static string RepoRoot()
    {
        var root = typeof(TestDatabase).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyMetadataAttribute), false)
            .Cast<System.Reflection.AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == "RepoRoot")?.Value;

        return root is not null && File.Exists(Path.Combine(root, "RoofingCRM.sln"))
            ? root
            : throw new InvalidOperationException($"RoofingCRM.sln not found in the recorded repo root '{root}'.");
    }

    /// <summary>sqlcmd's batch separator: GO alone on a line.</summary>
    [GeneratedRegex(@"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex GoSeparator();
}
