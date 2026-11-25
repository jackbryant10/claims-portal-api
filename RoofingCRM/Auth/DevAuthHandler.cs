using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace RoofingCRM.Auth;

public sealed class DevAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> schemeOptions,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IOptions<DevAuthOptions> devOptions,
    IOptions<Auth0Options> auth0Options)
    : AuthenticationHandler<AuthenticationSchemeOptions>(schemeOptions, logger, encoder)
{
    public const string SchemeName = "Dev";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(DevAuthOptions.Header, out var key) || string.IsNullOrWhiteSpace(key))
            return Task.FromResult(AuthenticateResult.NoResult());

        if (!devOptions.Value.Users.TryGetValue(key.ToString(), out var user))
            return Task.FromResult(AuthenticateResult.Fail($"Unknown dev user '{key}'. See DevAuth:Users in appsettings.Development.json."));

        var a = auth0Options.Value;
        var claims = new List<Claim>
        {
            new("sub", user.Sub),
            new(a.RoleClaim, user.Role),
        };
        if (user.Email is not null) claims.Add(new("email", user.Email));
        if (user.Name is not null) claims.Add(new("name", user.Name));
        if (user.ContractorId is not null) claims.Add(new(a.ContractorIdClaim, user.ContractorId.Value.ToString()));

        var identity = new ClaimsIdentity(claims, SchemeName, nameType: "name", roleType: a.RoleClaim);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)));
    }
}
