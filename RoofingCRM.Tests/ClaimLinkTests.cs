using System.Net;
using System.Net.Http.Json;
using RoofingCRM.Tests.Infrastructure;
using static RoofingCRM.Tests.Infrastructure.ApiFixture;

namespace RoofingCRM.Tests;

/// <summary>Web links on a claim, and submitting without an Eagle report.</summary>
public sealed class ClaimLinkTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private sealed record Created(int Id);
    private sealed record Link(int ClaimLinkId, string Url, string? Label, string? AddedByName);
    private sealed record Detail(List<Link> Links);

    private const byte Draft = 1, Submitted = 2, InfoRequested = 4;

    private async Task<int> AddLinkAsync(int claimId, string url = "https://drive.example.com/eagle.pdf", string? label = "Eagle report")
    {
        var response = await api.Client(ContractorA).PostJson($"/api/claims/{claimId}/links", new { url, label });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<Created>())!.Id;
    }

    private async Task<List<Link>> LinksAsync(string asUser, int claimId) =>
        (await api.Client(asUser).GetFromJsonAsync<Detail>($"/api/claims/{claimId}"))!.Links;

    [Fact]
    public async Task Contractor_adds_a_link_and_the_reviewer_sees_it()
    {
        var claim = await api.AddClaimAsync(api.AlphaId, InfoRequested);

        await AddLinkAsync(claim, " https://drive.example.com/eagle.pdf ", "  Eagle report ");

        var link = Assert.Single(await LinksAsync(ContractorA, claim));
        Assert.Equal(("https://drive.example.com/eagle.pdf", "Eagle report", "Contractor A"), (link.Url, link.Label, link.AddedByName));
        Assert.Single(await LinksAsync(ReviewerA, claim));   // the team sees it too
    }

    [Fact]
    public async Task Contractor_removes_a_link()
    {
        var claim = await api.AddClaimAsync(api.AlphaId, Draft);
        var linkId = await AddLinkAsync(claim);

        Assert.Equal(HttpStatusCode.NoContent, (await api.Client(ContractorA).DeleteAsync($"/api/claims/{claim}/links/{linkId}")).StatusCode);
        Assert.Empty(await LinksAsync(ContractorA, claim));
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("file:///C:/secret.pdf")]
    [InlineData("drive.example.com/eagle.pdf")]
    [InlineData("")]
    public async Task Only_full_http_addresses_are_accepted(string url)
    {
        var claim = await api.AddClaimAsync(api.AlphaId, Draft);

        var response = await api.Client(ContractorA).PostJson($"/api/claims/{claim}/links", new { url });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Links_only_change_while_the_contractor_can_edit_the_claim()
    {
        var claim = await api.AddClaimAsync(api.AlphaId, Submitted);

        var response = await api.Client(ContractorA).PostJson($"/api/claims/{claim}/links", new { url = "https://example.com/a.pdf" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Other_companies_and_the_team_cannot_add_links()
    {
        var claim = await api.AddClaimAsync(api.AlphaId, Draft);
        var body = new { url = "https://example.com/a.pdf" };

        Assert.Equal(HttpStatusCode.NotFound, (await api.Client(ContractorB).PostJson($"/api/claims/{claim}/links", body)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.Client(ReviewerA).PostJson($"/api/claims/{claim}/links", body)).StatusCode);
    }

    // ---------- submit rules ----------

    [Fact]
    public async Task A_claim_can_be_submitted_without_an_Eagle_report()
    {
        var claim = await api.AddClaimAsync(api.AlphaId, Draft);
        await api.AddUploadedFileAsync(claim, fileTypeId: 2);   // estimate
        await api.AddUploadedFileAsync(claim, fileTypeId: 3);   // photo

        var response = await api.Client(ContractorA).PostAsync($"/api/claims/{claim}/submit", null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(Submitted, await api.ClaimColumnAsync(claim, "StatusId"));
    }

    [Fact]
    public async Task The_estimate_and_a_photo_are_still_required()
    {
        var noEstimate = await api.AddClaimAsync(api.AlphaId, Draft);
        await api.AddUploadedFileAsync(noEstimate, fileTypeId: 3);
        var noPhoto = await api.AddClaimAsync(api.AlphaId, Draft);
        await api.AddUploadedFileAsync(noPhoto, fileTypeId: 2);
        await AddLinkAsync(noPhoto, "https://photos.example.com/album");   // a link doesn't count as a photo

        Assert.Equal(HttpStatusCode.BadRequest, (await api.Client(ContractorA).PostAsync($"/api/claims/{noEstimate}/submit", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await api.Client(ContractorA).PostAsync($"/api/claims/{noPhoto}/submit", null)).StatusCode);
    }
}
