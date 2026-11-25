using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace RoofingCRM.Auth;

public sealed class Auth0ManagementOptions
{
    public const string Section = "Auth0:Management";

    /// <summary>Machine-to-machine app authorized for the Auth0 Management API.</summary>
    public string ClientId { get; set; } = "";
    public string ClientSecret { get; set; } = "";

    /// <summary>Database connection new users are created in.</summary>
    public string Connection { get; set; } = "Username-Password-Authentication";

    /// <summary>How long an invite (password-set) link stays valid. Only used when the app sends the email.</summary>
    public int InviteLinkDays { get; set; } = 7;

    /// <summary>
    /// Who emails the invite. "Auth0": Auth0 sends its standard change-password
    /// email (built-in provider, testing only; needs Auth0:ClientId). "App": the API
    /// creates the link and sends its own invite email through IEmailSender.
    /// </summary>
    public string SendInvitesVia { get; set; } = "Auth0";

    public bool Auth0SendsInvites => string.Equals(SendInvitesVia, "Auth0", StringComparison.OrdinalIgnoreCase);

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(ClientSecret);
}

public sealed class Auth0ManagementException(HttpStatusCode status, string body)
    : Exception($"Auth0 Management API returned {(int)status}: {body}")
{
    public HttpStatusCode Status { get; } = status;
}

/// <summary>
/// The small slice of the Auth0 Management API the invite flow needs. Uses a
/// client-credentials token, cached until shortly before it expires (Auth0
/// limits how many M2M tokens a free tenant can issue per month).
/// </summary>
public sealed class Auth0Management(IHttpClientFactory httpFactory, IOptions<Auth0Options> auth0,
    IOptions<Auth0ManagementOptions> options)
{
    public const string HttpClientName = "auth0-management";

    private readonly SemaphoreSlim _tokenLock = new(1, 1);
    private string? _token;
    private DateTimeOffset _tokenExpires;

    private string Domain => auth0.Value.Domain.Trim().TrimEnd('/');
    private Auth0ManagementOptions O => options.Value;

    public bool IsConfigured => O.IsConfigured && !string.IsNullOrWhiteSpace(Domain);

    /// <summary>Creates a database user with an unusable random password. Returns the Auth0 user id.</summary>
    public async Task<string> CreateUserAsync(string email, string? name, object appMetadata, CancellationToken ct)
    {
        var user = await SendAsync<Auth0User>(HttpMethod.Post, "users", new
        {
            connection = O.Connection,
            email,
            name = string.IsNullOrWhiteSpace(name) ? null : name,
            password = RandomPassword(),   // never shown to anyone; the invite link replaces it
            email_verified = false,
            verify_email = false,          // our invite email does this job
            app_metadata = appMetadata,
        }, ct);
        return user!.UserId;
    }

    /// <summary>Finds a user in our database connection by email, or null.</summary>
    public async Task<Auth0User?> FindByEmailAsync(string email, CancellationToken ct)
    {
        var users = await SendAsync<List<Auth0User>>(HttpMethod.Get,
            $"users-by-email?email={Uri.EscapeDataString(email)}", null, ct);
        return users?.FirstOrDefault(u => u.Identities.Any(i => i.Connection == O.Connection));
    }

    /// <summary>
    /// A one-time link where the user sets their password. Using it also marks
    /// the email verified, then redirects to <paramref name="resultUrl"/>.
    /// </summary>
    public async Task<(Uri Url, DateTimeOffset ExpiresAt)> CreatePasswordLinkAsync(string userId, string resultUrl, CancellationToken ct)
    {
        var ttl = TimeSpan.FromDays(O.InviteLinkDays);
        var ticket = await SendAsync<TicketResponse>(HttpMethod.Post, "tickets/password-change", new
        {
            user_id = userId,
            result_url = resultUrl,
            ttl_sec = (int)ttl.TotalSeconds,
            mark_email_as_verified = true,
        }, ct);
        return (new Uri(ticket!.Ticket), DateTimeOffset.UtcNow.Add(ttl));
    }

    /// <summary>
    /// Has Auth0 email the user its standard change-password link (Authentication API,
    /// no management token). <see cref="Auth0Options.ClientId"/> must be an app the
    /// database connection is enabled for, i.e. the SPA.
    /// </summary>
    public async Task SendPasswordEmailAsync(string email, CancellationToken ct)
    {
        using var res = await httpFactory.CreateClient(HttpClientName).PostAsJsonAsync(
            $"https://{Domain}/dbconnections/change_password",
            new { client_id = auth0.Value.ClientId, email, connection = O.Connection }, ct);
        if (!res.IsSuccessStatusCode)
            throw new Auth0ManagementException(res.StatusCode, await res.Content.ReadAsStringAsync(ct));
    }

    private async Task<T?> SendAsync<T>(HttpMethod method, string path, object? body, CancellationToken ct)
    {
        if (!IsConfigured) throw new InvalidOperationException("Auth0 Management is not configured.");

        using var req = new HttpRequestMessage(method, $"https://{Domain}/api/v2/{path}");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await GetTokenAsync(ct));
        if (body is not null) req.Content = JsonContent.Create(body, options: JsonOpts);

        using var res = await httpFactory.CreateClient(HttpClientName).SendAsync(req, ct);
        if (!res.IsSuccessStatusCode)
            throw new Auth0ManagementException(res.StatusCode, await res.Content.ReadAsStringAsync(ct));
        return await res.Content.ReadFromJsonAsync<T>(ct);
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
                throw new Auth0ManagementException(res.StatusCode, await res.Content.ReadAsStringAsync(ct));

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

    private static string RandomPassword()
        => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)) + "aA1!";   // satisfies any password policy

    private static readonly System.Text.Json.JsonSerializerOptions JsonOpts = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private sealed record TokenResponse(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn);

    private sealed record TicketResponse([property: JsonPropertyName("ticket")] string Ticket);
}

public sealed record Auth0User(
    [property: JsonPropertyName("user_id")] string UserId,
    [property: JsonPropertyName("email")] string? Email,
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("email_verified")] bool EmailVerified,
    [property: JsonPropertyName("identities")] List<Auth0Identity> Identities);

public sealed record Auth0Identity([property: JsonPropertyName("connection")] string Connection);
