using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RoofingCRM.Auth;
using RoofingCRM.DataLayer;
using RoofingCRM.Services;

namespace RoofingCRM.Controllers
{
    /// <summary>
    /// Auth, caller lookups and error mapping shared by every controller.
    /// <para>
    /// The caller is resolved once per request by <see cref="CurrentUserMiddleware"/>: it reads the
    /// Auth0 claims, mirrors the user into dbo.AppUser and stores the result on the request. The
    /// properties below read that, never anything from the request body or query, so a contractor id
    /// always comes from the token.
    /// </para>
    /// </summary>
    [ApiController]
    [Authorize]
    public abstract class ApiControllerBase : ControllerBase
    {
        /// <summary>The signed-in user. Only null on anonymous endpoints, which don't read it.</summary>
        protected CurrentUser CurrentUser =>
            HttpContext.Items[CurrentUser.ItemKey] as CurrentUser
                ?? throw new InvalidOperationException("No current user. Is CurrentUserMiddleware registered after UseAuthentication?");

        /// <summary>dbo.AppUser.UserId of the caller.</summary>
        protected int UserId => CurrentUser.UserId;

        /// <summary>
        /// What the caller may see. Pass it to every repository/service call that reads or changes a
        /// claim, file, finding or contractor. See <see cref="AccessScope"/>.
        /// </summary>
        protected AccessScope Access => CurrentUser.Access;

        /// <summary>The caller's company. Only use on Contractor-policy actions.</summary>
        protected int ContractorId => CurrentUser.RequiredContractorId;

        /// <summary>Maps a failed proc/service outcome to a problem response.</summary>
        protected ObjectResult ProcProblem(ProcResult status, string? detail = null) => status switch
        {
            ProcResult.NotFound => Problem(detail ?? "Not found.", statusCode: StatusCodes.Status404NotFound),
            ProcResult.InvalidState => Problem(detail ?? "The claim is not in a state that allows this action.",
                statusCode: StatusCodes.Status409Conflict),
            ProcResult.ValidationFailed => Problem(detail ?? "The request is not valid.", statusCode: StatusCodes.Status400BadRequest),
            _ => throw new InvalidOperationException($"Unexpected proc result {(int)status}."),
        };

        protected ObjectResult ProcProblem(ServiceResult result) => ProcProblem(result.Status, result.Detail);

        /// <summary>204 on success, otherwise the problem response.</summary>
        protected ActionResult NoContentOrProblem(ServiceResult result) =>
            result.IsOk ? NoContent() : ProcProblem(result);
    }
}
