using System.Security.Claims;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using RoofingCRM.DataLayer;
using RoofingCRM.DataLayer.Interfaces.Users;

namespace RoofingCRM.Auth;

/// <summary>
/// For authenticated requests: reads the Auth0 claims, mirrors the user into
/// dbo.AppUser via AppUserUpsert and stores the resulting <see cref="CurrentUser"/>
/// on the request. The upsert result is cached briefly per token identity so we
/// don't write to SQL on every request.
/// Rejects tokens with a missing/unknown role or a contractor with no company (403).
/// </summary>
public sealed class CurrentUserMiddleware(RequestDelegate next)
{
    private static readonly TimeSpan CacheFor = TimeSpan.FromMinutes(5);

    public async Task InvokeAsync(HttpContext context, IAppUserRepository appUserRepository, IMemoryCache cache, IOptions<Auth0Options> auth0)
    {
        var principal = context.User;
        if (principal.Identity?.IsAuthenticated != true)
        {
            await next(context);
            return;
        }

        var a = auth0.Value;
        var sub = principal.FindFirstValue("sub");
        var role = principal.FindFirstValue(a.RoleClaim);
        // Auth0 access tokens carry these only if the post-login Action adds them (namespaced).
        var email = principal.FindFirstValue("email") ?? principal.FindFirstValue(a.EmailClaim);
        var name = principal.FindFirstValue("name") ?? principal.FindFirstValue(a.NameClaim);
        int? contractorId = int.TryParse(principal.FindFirstValue(a.ContractorIdClaim), out var cid) ? cid : null;

        if (string.IsNullOrEmpty(sub) || !Roles.IsValid(role) || (role == Roles.Contractor && contractorId is null))
        {
            // Just signed up and not yet set up: only the invite redeem endpoint may run, without a CurrentUser.
            if (!string.IsNullOrEmpty(sub)
                && context.GetEndpoint()?.Metadata.GetMetadata<AllowUnprovisionedUserAttribute>() is not null)
            {
                await next(context);
                return;
            }

            await Forbid(context, "Your account has not been set up for this application yet. Open the invite link you were emailed, or ask your contact to send a new one.");
            return;
        }
        if (role != Roles.Contractor) contractorId = null;

        var cacheKey = $"user:{sub}|{role}|{contractorId}|{email}|{name}";
        var user = await cache.GetOrCreateAsync(cacheKey, async entry =>
        {
            var (result, userId) = await appUserRepository.UpsertAsync(sub, email, name, role!, contractorId, context.RequestAborted);

            if (result != ProcResult.Ok)
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(30);
                return null;
            }
            entry.AbsoluteExpirationRelativeToNow = CacheFor;
            return new CurrentUser(userId, sub, role!, contractorId, email, name);
        });

        if (user is null)
        {
            await Forbid(context, "Your company account is not active. Contact support.");
            return;
        }

        context.Items[CurrentUser.ItemKey] = user;
        await next(context);
    }

    private static async Task Forbid(HttpContext context, string detail)
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        await TypedResults.Problem(detail, statusCode: StatusCodes.Status403Forbidden).ExecuteAsync(context);
    }
}
