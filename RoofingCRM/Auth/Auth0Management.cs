using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace RoofingCRM.Auth;

public sealed class Auth0ManagementOptions
{
    public const string Section = "Auth0:Management";

    /// <summary>
    /// Machine-to-machine app authorized for the Auth0 Management API with the scopes
    /// read:users and update:users.
    /// </summary>
    public string ClientId { get; set; } = "";
    public string ClientSecret { get; set; } = "";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(ClientSecret);
}

/// <summary>An identity-provider call failed. The body goes to the log, never to the client.</summary>
public sealed class IdentityProviderException(HttpStatusCode status, string body)
    : Exception($"Identity provider returned {(int)status}: {body}")
{
    public HttpStatusCode Status { get; } = status;
}

/// <summary>A user as the identity provider holds them.</summary>
/// <param name="Role">app_metadata.role, or null for someone who signed up but has not redeemed an invite.</param>
/// <param name="Name">Their name in Auth0. After a database sign-up Auth0 sets it to the email address.</param>
public sealed record IdentityUser(string AuthId, string? Email, bool EmailVerified, string? Role, string? Name = null);

/// <summary>
/// The identity-provider operations the invite flow needs. Auth0 in production
/// (<see cref="Auth0Management"/>); a fake in the tests.
/// </summary>
public interface IIdentityAdmin
{
    bool IsConfigured { get; }

    /// <returns>Null when there is no such user.</returns>
    Task<IdentityUser?> GetUserAsync(string authId, CancellationToken ct);

    /// <summary>
    /// Writes role and contractorId into app_metadata (the post-login Action turns them into token
    /// claims). A null <paramref name="contractorId"/> removes it. Optionally marks the email verified:
    /// the user proved they own it by opening the emailed invite link.
    /// </summary>
    /// <param name="name">Sets their Auth0 name (shown in the app); null leaves it as it is.</param>
    Task SetAccessAsync(string authId, string role, int? contractorId, bool markEmailVerified, string? name, CancellationToken ct);
}

/// <summary>
/// The small slice of the Auth0 Management API the invite flow needs. Uses a
/// client-credentials token, cached until shortly before it expires (Auth0
/// limits how many M2M tokens a free tenant can issue per month).
/// </summary>
public sealed class Auth0Management(IHttpClientFactory httpFactory, IOptions<Auth0Options> auth0,
    IOptions<Auth0ManagementOptions> options) : IIdentityAdmin
{
    public const string HttpClientName = "auth0-management";

    private readonly SemaphoreSlim _tokenLock = new(1, 1);
    private string? _token;
    private DateTimeOffset _tokenExpires;

    private string Domain => auth0.Value.Domain.Trim().TrimEnd('/');
    private Auth0ManagementOptions O => options.Value;

    public bool IsConfigured => O.IsConfigured && !string.IsNullOrWhiteSpace(Domain);

    public async Task<IdentityUser?> GetUserAsync(string authId, CancellationToken ct)
    {
        using var res = await SendAsync(HttpMethod.Get, $"users/{Uri.EscapeDataString(authId)}", null, ct, allowNotFound: true);
        if (res.StatusCode == HttpStatusCode.NotFound)
            return null;

        var user = (await res.Content.ReadFromJsonAsync<Auth0User>(ct))!;
        var role = user.AppMetadata is { ValueKind: JsonValueKind.Object } meta
                   && meta.TryGetProperty("role", out var r) && r.ValueKind == JsonValueKind.String
            ? r.GetString()
            : null;
        return new IdentityUser(user.UserId, user.Email, user.EmailVerified, string.IsNullOrWhiteSpace(role) ? null : role, user.Name);
    }

    public async Task SetAccessAsync(string authId, string role, int? contractorId, bool markEmailVerified, string? name,
        CancellationToken ct)
    {
        // JsonObject so contractorId: null is sent: Auth0 merges app_metadata and removes null keys.
        var body = new JsonObject
        {
            ["app_metadata"] = new JsonObject { ["role"] = role, ["contractorId"] = contractorId },
        };
        if (markEmailVerified)
            body["email_verified"] = true;
        if (!string.IsNullOrWhiteSpace(name))
            body["name"] = name.Trim();

        using var _ = await SendAsync(HttpMethod.Patch, $"users/{Uri.EscapeDataString(authId)}", body, ct);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, JsonNode? body, CancellationToken ct,
        bool allowNotFound = false)
    {
        if (!IsConfigured) throw new InvalidOperationException("Auth0 Management is not configured.");

        using var req = new HttpRequestMessage(method, $"https://{Domain}/api/v2/{path}");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await GetTokenAsync(ct));
        if (body is not null) req.Content = JsonContent.Create(body);

        var res = await httpFactory.CreateClient(HttpClientName).SendAsync(req, ct);
        if (res.IsSuccessStatusCode || (allowNotFound && res.StatusCode == HttpStatusCode.NotFound))
            return res;

        using (res)
            throw new IdentityProviderException(res.StatusCode, await res.Content.ReadAsStringAsync(ct));
    }

    private async Task<string> GetTokenAsync(CancellationToken ct)
    {
        if (_token is not null && DateTimeOffset.UtcNow < _tokenExpires) return _token;

        await _tokenLock.WaitAsync(ct);
        try
        {
            if (_token is not null && DateTimeOffset.UtcNow < _tokenExpires) return _token;

            using var res = await httpFactory.CreateClient(HttpClientName).PostAsJsonAsync($"https://{Domain}/oauth/token", new
            {
                grant_type = "client_credentials",
                client_id = O.ClientId,
                client_secret = O.ClientSecret,
                audience = $"https://{Domain}/api/v2/",
            }, ct);
            if (!res.IsSuccessStatusCode)
                throw new IdentityProviderException(res.StatusCode, await res.Content.ReadAsStringAsync(ct));

            var token = (await res.Content.ReadFromJsonAsync<TokenResponse>(ct))!;
            _token = token.AccessToken;
            _tokenExpires = DateTimeOffset.UtcNow.AddSeconds(Math.Max(60, token.ExpiresIn - 300));
            return _token;
        }
        finally
        {
            _tokenLock.Release();
        }
    }

    private sealed record TokenResponse(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn);

    private sealed record Auth0User(
        [property: JsonPropertyName("user_id")] string UserId,
        [property: JsonPropertyName("email")] string? Email,
        [property: JsonPropertyName("email_verified")] bool EmailVerified,
        [property: JsonPropertyName("app_metadata")] JsonElement? AppMetadata,
        [property: JsonPropertyName("name")] string? Name);
}
