using System.Net;
using System.Net.Http.Json;
using Microsoft.Data.SqlClient;
using RoofingCRM.Tests.Infrastructure;
using static RoofingCRM.Tests.Infrastructure.ApiFixture;

namespace RoofingCRM.Tests;

/// <summary>
/// Reviewers see and act on only the contractor companies they manage; admins see everything;
/// unassigned companies are admin-only. Runs the real procs through the HTTP API.
/// </summary>
public sealed class TeamScopingTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private sealed record ClaimRow(int ClaimId, int ContractorId);
    private sealed record ContractorRow(int ContractorId, string Name, int? AccountManagerUserId, string? AccountManagerName);

    // ---------- reads ----------

    [Fact]
    public async Task Reviewer_queue_shows_only_the_companies_they_manage()
    {
        var alpha = await api.AddClaimAsync(api.AlphaId);
        var bravo = await api.AddClaimAsync(api.BravoId);
        var charlie = await api.AddClaimAsync(api.CharlieId);

        var queue = await api.Client(ReviewerA).GetFromJsonAsync<List<ClaimRow>>("/api/claims");

        Assert.NotNull(queue);
        Assert.Contains(queue, c => c.ClaimId == alpha);
        Assert.DoesNotContain(queue, c => c.ClaimId == bravo || c.ClaimId == charlie);
        Assert.All(queue, c => Assert.Equal(api.AlphaId, c.ContractorId));
    }

    [Fact]
    public async Task Reviewer_queue_ignores_a_contractor_filter_for_another_reviewers_company()
    {
        await api.AddClaimAsync(api.BravoId);

        var queue = await api.Client(ReviewerA).GetFromJsonAsync<List<ClaimRow>>($"/api/claims?contractorId={api.BravoId}");

        Assert.NotNull(queue);
        Assert.Empty(queue);
    }

    [Fact]
    public async Task Admin_queue_shows_every_company_including_unassigned()
    {
        var alpha = await api.AddClaimAsync(api.AlphaId);
        var bravo = await api.AddClaimAsync(api.BravoId);
        var charlie = await api.AddClaimAsync(api.CharlieId);

        var queue = await api.Client(Admin).GetFromJsonAsync<List<ClaimRow>>("/api/claims");

        Assert.NotNull(queue);
        Assert.Contains(queue, c => c.ClaimId == alpha);
        Assert.Contains(queue, c => c.ClaimId == bravo);
        Assert.Contains(queue, c => c.ClaimId == charlie);
    }

    [Fact]
    public async Task Claim_detail_is_not_found_for_a_reviewer_who_does_not_manage_the_company()
    {
        var bravo = await api.AddClaimAsync(api.BravoId);

        Assert.Equal(HttpStatusCode.NotFound, (await api.Client(ReviewerA).GetAsync($"/api/claims/{bravo}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await api.Client(ReviewerB).GetAsync($"/api/claims/{bravo}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await api.Client(Admin).GetAsync($"/api/claims/{bravo}")).StatusCode);
    }

    [Fact]
    public async Task Unassigned_company_is_visible_to_admins_only()
    {
        var charlie = await api.AddClaimAsync(api.CharlieId);

        Assert.Equal(HttpStatusCode.NotFound, (await api.Client(ReviewerA).GetAsync($"/api/claims/{charlie}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.Client(ReviewerB).GetAsync($"/api/claims/{charlie}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await api.Client(Admin).GetAsync($"/api/claims/{charlie}")).StatusCode);
    }

    // ---------- every team action on another reviewer's claim ----------

    public static TheoryData<string> TeamActions => new()
    {
        "request-info", "send-findings", "assign", "add-finding", "update-finding", "delete-finding",
        "start-upload", "complete-upload", "download",
    };

    [Theory]
    [MemberData(nameof(TeamActions))]
    public async Task Reviewer_cannot_act_on_another_reviewers_claim(string action)
    {
        var claim = await api.AddClaimAsync(api.BravoId, statusId: 3);
        var finding = await api.AddFindingAsync(claim);
        var file = await api.AddUploadedFileAsync(claim);
        var client = api.Client(ReviewerA);

        var response = action switch
        {
            "request-info" => await client.PostJson($"/api/claims/{claim}/request-info", new { message = "Need more photos" }),
            "send-findings" => await client.PostAsync($"/api/claims/{claim}/send-findings", null),
            "assign" => await client.PostJson($"/api/claims/{claim}/assign", new { assignedToUserId = api.ReviewerAId }),
            "add-finding" => await client.PostJson($"/api/claims/{claim}/findings", new { description = "Drip edge", amount = 50 }),
            "update-finding" => await client.PutJson($"/api/claims/{claim}/findings/{finding}", new { description = "Changed", amount = 1 }),
            "delete-finding" => await client.DeleteAsync($"/api/claims/{claim}/findings/{finding}"),
            "start-upload" => await client.PostJson($"/api/claims/{claim}/files",
                new { fileTypeId = 4, fileName = "notes.pdf", contentType = "application/pdf" }),
            "complete-upload" => await client.PostAsync($"/api/claims/{claim}/files/{file}/complete", null),
            "download" => await client.GetAsync($"/api/claims/{claim}/files/{file}/download"),
            _ => throw new ArgumentOutOfRangeException(nameof(action)),
        };

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        // Nothing changed behind the 404.
        Assert.Equal(3, await api.ClaimColumnAsync(claim, "StatusId"));
        Assert.Equal(-1, await api.ClaimColumnAsync(claim, "AssignedToUserId"));
        Assert.Equal(1, await api.FindingCountAsync(claim));
    }

    [Fact]
    public async Task Reviewer_can_work_on_their_own_companies_claims()
    {
        var claim = await api.AddClaimAsync(api.AlphaId);
        var client = api.Client(ReviewerA);

        var created = await client.PostJson($"/api/claims/{claim}/findings", new { description = "Ridge vent", amount = 120 });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var upload = await client.PostJson($"/api/claims/{claim}/files",
            new { fileTypeId = 4, fileName = "notes.pdf", contentType = "application/pdf" });
        Assert.Equal(HttpStatusCode.OK, upload.StatusCode);

        var info = await client.PostJson($"/api/claims/{claim}/request-info", new { message = "Need the gutter photos" });
        Assert.Equal(HttpStatusCode.NoContent, info.StatusCode);
        Assert.Equal(4, await api.ClaimColumnAsync(claim, "StatusId"));
    }

    // ---------- claim assignment ----------

    [Fact]
    public async Task Claim_can_only_be_assigned_to_someone_who_can_see_it()
    {
        var claim = await api.AddClaimAsync(api.AlphaId);
        var client = api.Client(ReviewerA);

        var toOtherReviewer = await client.PostJson($"/api/claims/{claim}/assign", new { assignedToUserId = api.ReviewerBId });
        Assert.Equal(HttpStatusCode.BadRequest, toOtherReviewer.StatusCode);
        Assert.Equal(-1, await api.ClaimColumnAsync(claim, "AssignedToUserId"));

        var toAdmin = await client.PostJson($"/api/claims/{claim}/assign", new { assignedToUserId = api.AdminId });
        Assert.Equal(HttpStatusCode.NoContent, toAdmin.StatusCode);

        var toSelf = await client.PostJson($"/api/claims/{claim}/assign", new { assignedToUserId = api.ReviewerAId });
        Assert.Equal(HttpStatusCode.NoContent, toSelf.StatusCode);
        Assert.Equal(api.ReviewerAId, await api.ClaimColumnAsync(claim, "AssignedToUserId"));
    }

    // ---------- contractors ----------

    [Fact]
    public async Task Reviewer_sees_only_the_contractors_they_manage()
    {
        var mine = await api.Client(ReviewerA).GetFromJsonAsync<List<ContractorRow>>("/api/contractors");

        Assert.NotNull(mine);
        Assert.All(mine, c => Assert.Equal(api.ReviewerAId, c.AccountManagerUserId));
        Assert.Contains(mine, c => c.ContractorId == api.AlphaId && c.AccountManagerName == "Reviewer A");
        Assert.Equal(HttpStatusCode.NotFound, (await api.Client(ReviewerA).GetAsync($"/api/contractors/{api.BravoId}")).StatusCode);
    }

    [Fact]
    public async Task Admin_sees_every_contractor_with_its_account_manager()
    {
        var all = await api.Client(Admin).GetFromJsonAsync<List<ContractorRow>>("/api/contractors");

        Assert.NotNull(all);
        Assert.Contains(all, c => c.ContractorId == api.AlphaId && c.AccountManagerUserId == api.ReviewerAId);
        Assert.Contains(all, c => c.ContractorId == api.BravoId && c.AccountManagerUserId == api.ReviewerBId);
        Assert.Contains(all, c => c.ContractorId == api.CharlieId && c.AccountManagerUserId == null);
    }

    [Fact]
    public async Task Admin_can_create_a_contractor_with_an_account_manager()
    {
        var created = await api.Client(Admin).PostJson("/api/contractors", new { name = "Echo Roofing", accountManagerUserId = api.ReviewerAId });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var invalid = await api.Client(Admin).PostJson("/api/contractors", new { name = "Foxtrot Roofing", accountManagerUserId = 999999 });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task Reassigning_a_company_moves_its_claims_and_clears_stale_assignments()
    {
        var delta = await api.AddCompanyAsync("Delta Roofing", api.ReviewerBId);
        var claim = await api.AddClaimAsync(delta, statusId: 3, assignedToUserId: api.ReviewerBId);

        Assert.Equal(HttpStatusCode.Forbidden,
            (await api.Client(ReviewerA).PutJson($"/api/contractors/{delta}/account-manager", new { accountManagerUserId = api.ReviewerAId })).StatusCode);

        var moved = await api.Client(Admin).PutJson($"/api/contractors/{delta}/account-manager", new { accountManagerUserId = api.ReviewerAId });
        Assert.Equal(HttpStatusCode.NoContent, moved.StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await api.Client(ReviewerA).GetAsync($"/api/claims/{claim}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.Client(ReviewerB).GetAsync($"/api/claims/{claim}")).StatusCode);
        Assert.Equal(-1, await api.ClaimColumnAsync(claim, "AssignedToUserId"));   // reviewer B could no longer see it

        var toContractor = await api.Client(Admin).PutJson($"/api/contractors/{delta}/account-manager",
            new { accountManagerUserId = (int?)null });
        Assert.Equal(HttpStatusCode.NoContent, toContractor.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.Client(ReviewerA).GetAsync($"/api/claims/{claim}")).StatusCode);
    }

    [Fact]
    public async Task Account_manager_must_be_an_active_team_member()
    {
        var response = await api.Client(Admin).PutJson($"/api/contractors/{api.CharlieId}/account-manager",
            new { accountManagerUserId = 999999 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------- contractors are still isolated from each other ----------

    [Fact]
    public async Task Contractor_still_sees_only_their_own_company()
    {
        var alpha = await api.AddClaimAsync(api.AlphaId);
        var bravo = await api.AddClaimAsync(api.BravoId);

        Assert.Equal(HttpStatusCode.OK, (await api.Client(ContractorA).GetAsync($"/api/claims/{alpha}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.Client(ContractorA).GetAsync($"/api/claims/{bravo}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.Client(ContractorA).GetAsync("/api/contractors")).StatusCode);
    }

    // ---------- the scope parameter cannot be forgotten ----------

    [Theory]
    [InlineData("dbo.ClaimGetById", "@ClaimId")]
    [InlineData("dbo.ClaimGetListForTeam", null)]
    [InlineData("dbo.ContractorGetAll", null)]
    public async Task Procs_refuse_to_run_without_TeamScopeUserId(string proc, string? idParam)
    {
        await using var conn = await api.Db.OpenAsync();
        await using var cmd = new SqlCommand(proc, conn) { CommandType = System.Data.CommandType.StoredProcedure };
        if (idParam is not null)
            cmd.Parameters.AddWithValue(idParam, 1);

        var ex = await Assert.ThrowsAsync<SqlException>(() => cmd.ExecuteNonQueryAsync());
        Assert.Contains("@TeamScopeUserId", ex.Message);
    }
}
