using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace RoofingCRM.Auth;

public static class AuthSetup
{
    private const string SelectorScheme = "Auth0OrDev";

    public static IServiceCollection AddRoofingAuth(this IServiceCollection services, IConfiguration config, IHostEnvironment env)
    {
        services.Configure<Auth0Options>(config.GetSection(Auth0Options.Section));
        services.Configure<DevAuthOptions>(config.GetSection(DevAuthOptions.Section));

        var auth0 = config.GetSection(Auth0Options.Section).Get<Auth0Options>() ?? new Auth0Options();
        var devAuthEnabled = env.IsDevelopment() && config.GetValue<bool>($"{DevAuthOptions.Section}:Enabled");

        var auth = services.AddAuthentication(devAuthEnabled ? SelectorScheme : JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(o =>
            {
                if (!string.IsNullOrWhiteSpace(auth0.Domain))
                    o.Authority = $"https://{auth0.Domain.Trim().TrimEnd('/')}/";
                o.Audience = auth0.Audience;
                o.MapInboundClaims = false;   // keep "sub", "email" etc. as Auth0 sends them
                o.TokenValidationParameters.NameClaimType = "name";
                o.TokenValidationParameters.RoleClaimType = auth0.RoleClaim;
            });

        if (devAuthEnabled)
        {
            auth.AddScheme<AuthenticationSchemeOptions, DevAuthHandler>(DevAuthHandler.SchemeName, null)
                .AddPolicyScheme(SelectorScheme, SelectorScheme, o => o.ForwardDefaultSelector = ctx =>
                    ctx.Request.Headers.ContainsKey(DevAuthOptions.Header)
                        ? DevAuthHandler.SchemeName
                        : JwtBearerDefaults.AuthenticationScheme);
        }

        services.AddAuthorizationBuilder()
            .AddPolicy(Policies.Contractor, p => p.RequireAuthenticatedUser().RequireRole(Roles.Contractor))
            .AddPolicy(Policies.Team, p => p.RequireAuthenticatedUser().RequireRole(Roles.Reviewer, Roles.Admin))
            .AddPolicy(Policies.Admin, p => p.RequireAuthenticatedUser().RequireRole(Roles.Admin))
            .SetFallbackPolicy(new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser().Build());   // everything requires sign-in unless marked AllowAnonymous

        return services;
    }
}
