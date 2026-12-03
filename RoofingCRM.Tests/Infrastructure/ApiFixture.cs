using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using RoofingCRM.Auth;
using RoofingCRM.Infrastructure.Notifications;

namespace RoofingCRM.Tests.Infrastructure;

/// <summary>
/// The API running in-process against a <see cref="TestDatabase"/>, with dev sign-in users for each
/// persona. Seeds three companies: Alpha (managed by reviewer A), Bravo (managed by reviewer B) and
/// Charlie (unassigned, so admins only). Tests that change data create their own claims.
/// </summary>
public sealed class ApiFixture : IAsyncLifetime
{
    // X-Dev-User keys
    public const string ReviewerA = "test-reviewer-a";
    public const string ReviewerB = "test-reviewer-b";
    public const string Admin = "test-admin";
    public const string ContractorA = "test-contractor-a";
    public const string ContractorB = "test-contractor-b";

    /// <summary>
    /// Signed up in Auth0 but no role yet (no app_metadata), as right after sign-up. Each test that
    /// redeems takes its own one; their Auth0 records live in <see cref="Identity"/>.
    /// </summary>
    public static readonly string[] NewUsers = ["test-new-1", "test-new-2", "test-new-3", "test-new-4", "test-new-5", "test-new-6", "test-new-7"];

    private WebApplicationFactory<Program>? _factory;

    public TestDatabase Db { get; private set; } = null!;

    public FakeIdentityAdmin Identity { get; } = new();
    public FakeEmailSender Email { get; } = new();

    public int ReviewerAId { get; private set; }
    public int ReviewerBId { get; private set; }
    public int AdminId { get; private set; }
    public int AlphaId { get; private set; }
    public int BravoId { get; private set; }
    public int CharlieId { get; private set; }

    private int _contractorAUserId, _contractorBUserId, _contractorCUserId;

    public async Task InitializeAsync()
    {
        Db = await TestDatabase.CreateAsync();

        ReviewerAId = await AddUserAsync(ReviewerA, "Reviewer A", "Reviewer", null);
        ReviewerBId = await AddUserAsync(ReviewerB, "Reviewer B", "Reviewer", null);
        AdminId = await AddUserAsync(Admin, "Admin", "Admin", null);

        AlphaId = await AddCompanyAsync("Alpha Roofing", ReviewerAId);
        BravoId = await AddCompanyAsync("Bravo Roofing", ReviewerBId);
        CharlieId = await AddCompanyAsync("Charlie Roofing", null);

        _contractorAUserId = await AddUserAsync(ContractorA, "Contractor A", "Contractor", AlphaId);
        _contractorBUserId = await AddUserAsync(ContractorB, "Contractor B", "Contractor", BravoId);
        _contractorCUserId = await AddUserAsync("test-contractor-c", "Contractor C", "Contractor", CharlieId);

        List<KeyValuePair<string, string?>> settings =
        [
            new("ConnectionStrings:SqlServer", Db.ConnectionString),
            new("Notifications:TeamEmail", "team@example.test"),
            .. DevUser(ReviewerA, "Reviewer"),
            .. DevUser(ReviewerB, "Reviewer"),
            .. DevUser(Admin, "Admin"),
            .. DevUser(ContractorA, "Contractor", AlphaId),
            .. DevUser(ContractorB, "Contractor", BravoId),
            .. NewUsers.SelectMany(u => DevUser(u, "")),
        ];

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment(Environments.Development);   // DevAuth only works in Development
            b.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(settings));
            b.ConfigureTestServices(services =>
            {
                services.RemoveAll<IIdentityAdmin>();
                services.AddSingleton<IIdentityAdmin>(Identity);
                services.RemoveAll<IEmailSender>();
                services.AddSingleton<IEmailSender>(Email);
            });
        });
    }

    /// <summary>The "sub" a dev user signs in with.</summary>
    public static string AuthId(string key) => $"test|{key}";

    /// <summary>
    /// Puts a signed-up-but-not-set-up user into the fake Auth0 with the given email. Like Auth0 after a
    /// database sign-up, their name is their email unless <paramref name="name"/> says otherwise.
    /// </summary>
    public void SignedUp(string newUser, string email, bool emailVerified = false, string? name = null) =>
        Identity.Users[AuthId(newUser)] = new IdentityUser(AuthId(newUser), email, emailVerified, Role: null, Name: name ?? email);

    public async Task DisposeAsync()
    {
        if (_factory is not null)
            await _factory.DisposeAsync();
        await Db.DisposeAsync();
    }

    /// <summary>An HTTP client signed in as <paramref name="devUser"/> (one of the constants above).</summary>
    public HttpClient Client(string devUser)
    {
        var client = _factory!.CreateClient();
        client.DefaultRequestHeaders.Add("X-Dev-User", devUser);
        return client;
    }

    /// <summary>A claim for the company, already past Draft so the team can see it.</summary>
    public Task<int> AddClaimAsync(int contractorId, byte statusId = 2, int? assignedToUserId = null) =>
        Db.ScalarIntAsync("""
            INSERT dbo.Claim (ContractorId, SubmittedByUserId, HomeownerName, ClaimNumber, StatusId, AssignedToUserId, SubmittedAt)
            VALUES (@ContractorId, @SubmittedBy, N'Test Homeowner', N'T-' + CONVERT(NVARCHAR(36), NEWID()), @StatusId, @AssignedTo, SYSUTCDATETIME());
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """,
            ("@ContractorId", contractorId), ("@SubmittedBy", SubmitterFor(contractorId)), ("@StatusId", statusId),
            ("@AssignedTo", assignedToUserId));

    public Task<int> AddFindingAsync(int claimId) =>
        Db.ScalarIntAsync("""
            INSERT dbo.Finding (ClaimId, Description, Amount, CreatedByUserId)
            VALUES (@ClaimId, N'Seeded finding', 100, @Admin);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """, ("@ClaimId", claimId), ("@Admin", AdminId));

    /// <param name="fileTypeId">1 Eagle report, 2 estimate, 3 photo (default), 4 supporting.</param>
    public Task<int> AddUploadedFileAsync(int claimId, byte fileTypeId = 3) =>
        Db.ScalarIntAsync("""
            INSERT dbo.ClaimFile (ClaimId, FileTypeId, OriginalFileName, BlobContainer, BlobName, ContentType, SizeBytes, IsUploaded, UploadedAt, UploadedByUserId)
            VALUES (@ClaimId, @FileTypeId, N'seeded-file', 'claim-files', CONCAT('claims/', @ClaimId, '/', NEWID()), 'application/pdf', 1000, 1, SYSUTCDATETIME(), @Admin);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """, ("@ClaimId", claimId), ("@FileTypeId", fileTypeId), ("@Admin", AdminId));

    public Task<int> AddCompanyAsync(string name, int? accountManagerUserId) =>
        Db.ScalarIntAsync("""
            INSERT dbo.Contractor (Name, AccountManagerUserId) VALUES (@Name, @Manager);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """, ("@Name", name), ("@Manager", accountManagerUserId));

    /// <summary>Reads one int column of a claim, e.g. StatusId. -1 for NULL.</summary>
    public Task<int> ClaimColumnAsync(int claimId, string column) =>
        Db.ScalarIntAsync($"SELECT ISNULL(CAST({column} AS INT), -1) FROM dbo.Claim WHERE ClaimId = @ClaimId", ("@ClaimId", claimId));

    public Task<int> FindingCountAsync(int claimId) =>
        Db.ScalarIntAsync("SELECT COUNT(*) FROM dbo.Finding WHERE ClaimId = @ClaimId AND IsDeleted = 0", ("@ClaimId", claimId));

    private int SubmitterFor(int contractorId) =>
        contractorId == AlphaId ? _contractorAUserId
        : contractorId == BravoId ? _contractorBUserId
        : _contractorCUserId;   // any user satisfies the FK for other test companies

    private Task<int> AddUserAsync(string key, string name, string role, int? contractorId) =>
        Db.ScalarIntAsync("""
            INSERT dbo.AppUser (AuthId, Email, DisplayName, Role, ContractorId)
            VALUES (@AuthId, @Email, @Name, @Role, @ContractorId);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """,
            ("@AuthId", AuthId(key)), ("@Email", $"{key}@example.test"), ("@Name", name), ("@Role", role),
            ("@ContractorId", contractorId));


    private static IEnumerable<KeyValuePair<string, string?>> DevUser(string key, string role, int? contractorId = null)
    {
        var p = $"DevAuth:Users:{key}:";
        yield return new(p + "Sub", AuthId(key));
        yield return new(p + "Email", $"{key}@example.test");
        yield return new(p + "Role", role);
        if (contractorId is not null)
            yield return new(p + "ContractorId", contractorId.Value.ToString());
    }
}

public static class HttpExtensions
{
    public static Task<HttpResponseMessage> PostJson(this HttpClient client, string url, object body) =>
        client.PostAsJsonAsync(url, body);

    public static Task<HttpResponseMessage> PutJson(this HttpClient client, string url, object body) =>
        client.PutAsJsonAsync(url, body);
}
