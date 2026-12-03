using System.Net;
using System.Net.Http.Json;
using RoofingCRM.Tests.Infrastructure;
using static RoofingCRM.Tests.Infrastructure.ApiFixture;

namespace RoofingCRM.Tests;

/// <summary>
/// The sign-up flow: a team member invites by email, the invitee signs up in Auth0 (faked here) and
/// redeems the link, which writes their role and company into Auth0. Reviewers only manage invites
/// for their own companies.
/// </summary>
public sealed class InviteTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private sealed record Invite(int InvitationId, string Email, string Role, int? ContractorId, string? ContractorName,
        string? InviteUrl, bool? EmailSent, bool IsExpired);
    private sealed record Lookup(string Email, string Role, string? CompanyName, string? InvitedByName);
    private sealed record Redeemed(string Role, int? ContractorId);
    private sealed record ContractorRow(int ContractorId, string Name, int? AccountManagerUserId);

    private static string NewEmail() => $"invitee-{Guid.NewGuid():N}@example.test";

    private async Task<Invite> InviteAsync(string asUser, object body)
    {
        var response = await api.Client(asUser).PostJson("/api/invites", body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<Invite>())!;
    }

    private Task<HttpResponseMessage> RedeemAsync(string newUser, string token) =>
        api.Client(newUser).PostJson("/api/invites/redeem", new { token });

    private Task<HttpResponseMessage> LookupAsync(string token) =>
        api.Client("").PostJson("/api/invites/lookup", new { token });

    // ---------- the happy path ----------

    [Fact]
    public async Task Reviewer_invites_a_new_company_and_the_contractor_signs_up()
    {
        var email = NewEmail();
        var invite = await InviteAsync(ReviewerA, new { email, name = "Pat Roofer", companyName = "Golf Roofing" });

        // A new company, managed by the reviewer who invited them.
        Assert.True(invite.EmailSent);
        Assert.Equal("Golf Roofing", invite.ContractorName);
        var mine = await api.Client(ReviewerA).GetFromJsonAsync<List<ContractorRow>>("/api/contractors");
        Assert.Contains(mine!, c => c.ContractorId == invite.ContractorId && c.AccountManagerUserId == api.ReviewerAId);

        // The emailed link is the one in the response.
        var token = api.Email.LastInviteToken(email);
        Assert.EndsWith(token, invite.InviteUrl);

        // The join page can show who invited them, without signing in.
        var lookup = await (await LookupAsync(token)).Content.ReadFromJsonAsync<Lookup>();
        Assert.Equal(("Golf Roofing", "Reviewer A", email), (lookup!.CompanyName, lookup.InvitedByName, lookup.Email));

        // Sign up (fake Auth0), then redeem.
        var newUser = NewUsers[0];
        api.SignedUp(newUser, email.ToUpperInvariant());   // email matching ignores case
        var redeem = await RedeemAsync(newUser, token);
        Assert.Equal(HttpStatusCode.OK, redeem.StatusCode);
        Assert.Equal(new Redeemed("Contractor", invite.ContractorId), await redeem.Content.ReadFromJsonAsync<Redeemed>());

        var auth0User = api.Identity.Users[AuthId(newUser)];
        Assert.Equal("Contractor", auth0User.Role);
        Assert.True(auth0User.EmailVerified);   // opening the emailed link proved they own the address
        Assert.Equal(invite.ContractorId, api.Identity.ContractorIds[AuthId(newUser)]);

        // The link is single use and the invite leaves the open list.
        Assert.Equal(HttpStatusCode.NotFound, (await LookupAsync(token)).StatusCode);
        var open = await api.Client(ReviewerA).GetFromJsonAsync<List<Invite>>("/api/invites");
        Assert.DoesNotContain(open!, i => i.InvitationId == invite.InvitationId);
    }

    [Fact]
    public async Task Admin_can_invite_a_team_member_who_gets_the_invites_name()
    {
        var email = NewEmail();
        var invite = await InviteAsync(Admin, new { email, name = " Sam Reviewer ", role = "Reviewer" });
        Assert.Null(invite.ContractorId);

        var newUser = NewUsers[1];
        api.SignedUp(newUser, email, emailVerified: true);   // Auth0 named them after their email
        var redeem = await RedeemAsync(newUser, api.Email.LastInviteToken(email));

        Assert.Equal(new Redeemed("Reviewer", null), await redeem.Content.ReadFromJsonAsync<Redeemed>());
        Assert.Null(api.Identity.ContractorIds[AuthId(newUser)]);
        Assert.Equal("Sam Reviewer", api.Identity.Users[AuthId(newUser)].Name);
    }

    [Fact]
    public async Task A_name_they_already_have_is_kept()
    {
        var email = NewEmail();
        await InviteAsync(ReviewerA, new { email, name = "Typed By Reviewer", contractorId = api.AlphaId });

        var newUser = NewUsers[6];
        api.SignedUp(newUser, email, name: "Alex Fromgoogle");
        Assert.Equal(HttpStatusCode.OK, (await RedeemAsync(newUser, api.Email.LastInviteToken(email))).StatusCode);

        Assert.Equal("Alex Fromgoogle", api.Identity.Users[AuthId(newUser)].Name);
    }

    [Fact]
    public async Task Team_invites_need_a_name()
    {
        var response = await api.Client(Admin).PostJson("/api/invites", new { email = NewEmail(), role = "Reviewer" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Reviewer_can_invite_another_user_into_a_company_they_manage()
    {
        var invite = await InviteAsync(ReviewerA, new { email = NewEmail(), contractorId = api.AlphaId });

        Assert.Equal(api.AlphaId, invite.ContractorId);
    }

    // ---------- scoping ----------

    [Fact]
    public async Task Reviewer_cannot_invite_into_another_reviewers_company_or_invite_team_members()
    {
        var client = api.Client(ReviewerA);

        Assert.Equal(HttpStatusCode.NotFound, (await client.PostJson("/api/invites", new { email = NewEmail(), contractorId = api.BravoId })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostJson("/api/invites", new { email = NewEmail(), contractorId = api.CharlieId })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostJson("/api/invites", new { email = NewEmail(), name = "Pat Admin", role = "Admin" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostJson("/api/invites",
            new { email = NewEmail(), companyName = "Hotel Roofing", accountManagerUserId = api.ReviewerBId })).StatusCode);
    }

    [Fact]
    public async Task Reviewers_only_see_and_manage_invites_for_their_own_companies()
    {
        var bravoInvite = await InviteAsync(ReviewerB, new { email = NewEmail(), contractorId = api.BravoId });

        var aList = await api.Client(ReviewerA).GetFromJsonAsync<List<Invite>>("/api/invites");
        Assert.DoesNotContain(aList!, i => i.InvitationId == bravoInvite.InvitationId);
        Assert.Equal(HttpStatusCode.NotFound, (await api.Client(ReviewerA).PostAsync($"/api/invites/{bravoInvite.InvitationId}/resend", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.Client(ReviewerA).DeleteAsync($"/api/invites/{bravoInvite.InvitationId}")).StatusCode);

        var adminList = await api.Client(Admin).GetFromJsonAsync<List<Invite>>("/api/invites");
        Assert.Contains(adminList!, i => i.InvitationId == bravoInvite.InvitationId);
    }

    [Fact]
    public async Task Contractors_cannot_use_the_team_invite_endpoints()
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await api.Client(ContractorA).GetAsync("/api/invites")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await api.Client(ContractorA).PostJson("/api/invites", new { email = NewEmail(), contractorId = api.AlphaId })).StatusCode);
    }

    // ---------- redeem rules ----------

    [Fact]
    public async Task Redeem_requires_the_invited_email_and_leaves_the_invite_usable_otherwise()
    {
        var email = NewEmail();
        await InviteAsync(ReviewerA, new { email, contractorId = api.AlphaId });
        var token = api.Email.LastInviteToken(email);

        var newUser = NewUsers[2];
        api.SignedUp(newUser, "someone-else@example.test");
        Assert.Equal(HttpStatusCode.Forbidden, (await RedeemAsync(newUser, token)).StatusCode);
        Assert.Null(api.Identity.Users[AuthId(newUser)].Role);
        Assert.Equal(HttpStatusCode.OK, (await LookupAsync(token)).StatusCode);
    }

    [Fact]
    public async Task Someone_already_set_up_cannot_redeem()
    {
        var email = NewEmail();
        await InviteAsync(ReviewerA, new { email, contractorId = api.AlphaId });
        api.Identity.Users[AuthId(ContractorA)] = new(AuthId(ContractorA), email, EmailVerified: true, Role: "Contractor");

        // A contractor with a role reaches redeem (it allows anyone signed in) but is turned away.
        var response = await api.Client(ContractorA).PostJson("/api/invites/redeem", new { token = api.Email.LastInviteToken(email) });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Redeem_needs_a_sign_in()
    {
        var response = await api.Client("").PostJson("/api/invites/redeem", new { token = "anything" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task A_failed_Auth0_update_releases_the_invite_for_a_retry()
    {
        var email = NewEmail();
        await InviteAsync(ReviewerA, new { email, contractorId = api.AlphaId });
        var token = api.Email.LastInviteToken(email);
        var newUser = NewUsers[3];
        api.SignedUp(newUser, email);

        api.Identity.FailNextUpdate = true;
        Assert.Equal(HttpStatusCode.BadGateway, (await RedeemAsync(newUser, token)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LookupAsync(token)).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await RedeemAsync(newUser, token)).StatusCode);
    }

    [Fact]
    public async Task Signed_up_users_without_a_role_can_only_look_up_and_redeem_invites()
    {
        var email = NewEmail();
        await InviteAsync(ReviewerA, new { email, contractorId = api.AlphaId });
        api.SignedUp(NewUsers[4], email);
        var client = api.Client(NewUsers[4]);

        // The join page checks the invite after sign-up, before redeeming it.
        var lookup = await client.PostJson("/api/invites/lookup", new { token = api.Email.LastInviteToken(email) });
        Assert.Equal(HttpStatusCode.OK, lookup.StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/claims")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/invites")).StatusCode);
    }

    // ---------- link lifecycle ----------

    [Fact]
    public async Task Resend_replaces_the_link()
    {
        var email = NewEmail();
        var invite = await InviteAsync(ReviewerA, new { email, contractorId = api.AlphaId });
        var oldToken = api.Email.LastInviteToken(email);

        var resent = await api.Client(ReviewerA).PostAsync($"/api/invites/{invite.InvitationId}/resend", null);
        Assert.Equal(HttpStatusCode.OK, resent.StatusCode);
        var newToken = api.Email.LastInviteToken(email);

        Assert.NotEqual(oldToken, newToken);
        Assert.Equal(HttpStatusCode.NotFound, (await LookupAsync(oldToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LookupAsync(newToken)).StatusCode);
    }

    [Fact]
    public async Task Expired_links_stop_working_but_can_be_resent()
    {
        var email = NewEmail();
        var invite = await InviteAsync(ReviewerA, new { email, contractorId = api.AlphaId });
        var token = api.Email.LastInviteToken(email);
        await api.Db.ScalarIntAsync("UPDATE dbo.Invitation SET ExpiresAt = DATEADD(DAY, -1, SYSUTCDATETIME()) WHERE InvitationId = @Id; SELECT @@ROWCOUNT",
            ("@Id", invite.InvitationId));

        Assert.Equal(HttpStatusCode.NotFound, (await LookupAsync(token)).StatusCode);
        var open = await api.Client(ReviewerA).GetFromJsonAsync<List<Invite>>("/api/invites");
        Assert.Contains(open!, i => i.InvitationId == invite.InvitationId && i.IsExpired);

        Assert.Equal(HttpStatusCode.OK, (await api.Client(ReviewerA).PostAsync($"/api/invites/{invite.InvitationId}/resend", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LookupAsync(api.Email.LastInviteToken(email))).StatusCode);
    }

    [Fact]
    public async Task Revoked_links_stop_working()
    {
        var email = NewEmail();
        var invite = await InviteAsync(ReviewerA, new { email, contractorId = api.AlphaId });
        var token = api.Email.LastInviteToken(email);

        Assert.Equal(HttpStatusCode.NoContent, (await api.Client(ReviewerA).DeleteAsync($"/api/invites/{invite.InvitationId}")).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await LookupAsync(token)).StatusCode);
        api.SignedUp(NewUsers[5], email);
        Assert.Equal(HttpStatusCode.NotFound, (await RedeemAsync(NewUsers[5], token)).StatusCode);
    }

    [Fact]
    public async Task One_open_invite_per_email_and_none_for_existing_accounts()
    {
        var email = NewEmail();
        await InviteAsync(ReviewerA, new { email, contractorId = api.AlphaId });

        Assert.Equal(HttpStatusCode.Conflict,
            (await api.Client(ReviewerA).PostJson("/api/invites", new { email, contractorId = api.AlphaId })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,   // contractor A's seeded account
            (await api.Client(ReviewerA).PostJson("/api/invites", new { email = $"{ContractorA}@example.test", contractorId = api.AlphaId })).StatusCode);
    }

    [Fact]
    public async Task A_failed_email_still_creates_the_invite_and_returns_the_link()
    {
        api.Email.Fail = true;
        try
        {
            var invite = await InviteAsync(ReviewerA, new { email = NewEmail(), contractorId = api.AlphaId });

            Assert.False(invite.EmailSent);
            Assert.Contains("/join?invite=", invite.InviteUrl);
        }
        finally
        {
            api.Email.Fail = false;
        }
    }

    [Fact]
    public async Task Unknown_tokens_are_not_found()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await LookupAsync("not-a-real-token")).StatusCode);
    }

    [Fact]
    public async Task Bad_requests_are_rejected_before_anything_is_created()
    {
        var client = api.Client(Admin);

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostJson("/api/invites", new { email = "not-an-email", contractorId = api.AlphaId })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostJson("/api/invites", new { email = NewEmail() })).StatusCode);   // no company
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostJson("/api/invites", new { email = NewEmail(), contractorId = api.AlphaId, companyName = "Both" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostJson("/api/invites", new { email = NewEmail(), companyName = "India Roofing", accountManagerUserId = 999999 })).StatusCode);
    }
}
