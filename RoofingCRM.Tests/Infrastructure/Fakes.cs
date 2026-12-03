using System.Collections.Concurrent;
using System.Net;
using System.Text.RegularExpressions;
using RoofingCRM.Auth;
using RoofingCRM.Infrastructure.Notifications;

namespace RoofingCRM.Tests.Infrastructure;

/// <summary>Auth0 stand-in: users live in a dictionary keyed by "sub".</summary>
public sealed class FakeIdentityAdmin : IIdentityAdmin
{
    public ConcurrentDictionary<string, IdentityUser> Users { get; } = new();

    /// <summary>When true, the next SetAccessAsync fails like an Auth0 outage.</summary>
    public bool FailNextUpdate { get; set; }

    public bool IsConfigured => true;

    public Task<IdentityUser?> GetUserAsync(string authId, CancellationToken ct) =>
        Task.FromResult(Users.TryGetValue(authId, out var u) ? u : null);

    public Task SetAccessAsync(string authId, string role, int? contractorId, bool markEmailVerified, string? name, CancellationToken ct)
    {
        if (FailNextUpdate)
        {
            FailNextUpdate = false;
            throw new IdentityProviderException(HttpStatusCode.ServiceUnavailable, "fake outage");
        }

        var u = Users[authId];
        Users[authId] = u with
        {
            Role = role,
            EmailVerified = u.EmailVerified || markEmailVerified,
            Name = string.IsNullOrWhiteSpace(name) ? u.Name : name,
        };
        ContractorIds[authId] = contractorId;
        return Task.CompletedTask;
    }

    public ConcurrentDictionary<string, int?> ContractorIds { get; } = new();
}

/// <summary>Keeps every email so tests can read the invite link out of it.</summary>
public sealed partial class FakeEmailSender : IEmailSender
{
    public sealed record Sent(string To, string Subject, string Body);

    public ConcurrentQueue<Sent> Messages { get; } = new();

    public bool Fail { get; set; }

    public Task SendAsync(string to, string subject, string body, CancellationToken token)
    {
        if (Fail)
            throw new InvalidOperationException("fake SMTP failure");
        Messages.Enqueue(new Sent(to, subject, body));
        return Task.CompletedTask;
    }

    /// <summary>The invite token from the most recent email to <paramref name="to"/>.</summary>
    public string LastInviteToken(string to)
    {
        var mail = Messages.Last(m => string.Equals(m.To, to, StringComparison.OrdinalIgnoreCase));
        return InviteLink().Match(mail.Body).Groups[1].Value;
    }

    [GeneratedRegex(@"/join\?invite=([A-Za-z0-9_-]+)")]
    private static partial Regex InviteLink();
}
