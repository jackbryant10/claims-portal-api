namespace RoofingCRM.Auth;

public static class Roles
{
    public const string Contractor = "Contractor";
    public const string Reviewer = "Reviewer";
    public const string Admin = "Admin";

    public static bool IsValid(string? role) => role is Contractor or Reviewer or Admin;
}

public static class Policies
{
    /// <summary>Contractor company users.</summary>
    public const string Contractor = "Contractor";

    /// <summary>The review team: Reviewer or Admin.</summary>
    public const string Team = "Team";

    public const string Admin = "Admin";
}

public sealed class Auth0Options
{
    public const string Section = "Auth0";

    /// <summary>e.g. your-tenant.us.auth0.com (no scheme).</summary>
    public string Domain { get; set; } = "";

    /// <summary>Client ID of the Angular SPA app (not secret).</summary>
    public string ClientId { get; set; } = "";

    /// <summary>The API identifier configured in Auth0.</summary>
    public string Audience { get; set; } = "";

    /// <summary>
    /// Prefix of the custom claims set by the Auth0 post-login action, e.g.
    /// https://your-domain.com gives https://your-domain.com/role and .../contractorId.
    /// </summary>
    public string ClaimNamespace { get; set; } = "";

    public string RoleClaim => $"{ClaimNamespace.TrimEnd('/')}/role";
    public string ContractorIdClaim => $"{ClaimNamespace.TrimEnd('/')}/contractorId";
    public string EmailClaim => $"{ClaimNamespace.TrimEnd('/')}/email";
    public string NameClaim => $"{ClaimNamespace.TrimEnd('/')}/name";
}

/// <summary>
/// Development-only sign-in: send "X-Dev-User: contractor" (a key under DevAuth:Users)
/// and the request is authenticated as that user with the same claims Auth0 would issue.
/// Never enabled outside the Development environment.
/// </summary>
public sealed class DevAuthOptions
{
    public const string Section = "DevAuth";
    public const string Header = "X-Dev-User";

    public bool Enabled { get; set; }
    public Dictionary<string, DevUser> Users { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed class DevUser
{
    public string Sub { get; set; } = "";
    public string? Email { get; set; }
    public string? Name { get; set; }
    public string Role { get; set; } = "";
    public int? ContractorId { get; set; }
}
