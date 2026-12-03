using System.Net;
using RoofingCRM.Tests.Infrastructure;
using static RoofingCRM.Tests.Infrastructure.ApiFixture;

namespace RoofingCRM.Tests;

/// <summary>Workflow emails are queued by the request and sent by the background worker.</summary>
public sealed class NotificationTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private const byte Draft = 1;

    [Fact]
    public async Task Submitting_a_claim_emails_the_team_in_the_background()
    {
        var claim = await api.AddClaimAsync(api.AlphaId, Draft);
        await api.AddUploadedFileAsync(claim, fileTypeId: 2);   // estimate
        await api.AddUploadedFileAsync(claim, fileTypeId: 3);   // photo

        var response = await api.Client(ContractorA).PostAsync($"/api/claims/{claim}/submit", null);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var link = $"/review/{claim}";
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!api.Email.Messages.Any(m => m.Body.Contains(link)) && DateTime.UtcNow < deadline)
            await Task.Delay(50);

        var mail = Assert.Single(api.Email.Messages, m => m.Body.Contains(link));
        Assert.StartsWith("New claim:", mail.Subject);
    }
}
