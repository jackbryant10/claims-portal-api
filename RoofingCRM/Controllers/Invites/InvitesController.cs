using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RoofingCRM.Auth;
using RoofingCRM.DTO.Requests.Invites;
using RoofingCRM.DTO.Responses.Invites;
using RoofingCRM.Services.Interfaces.Invites;
using RoofingCRM.Services.Invites;
using System.ComponentModel.DataAnnotations;

namespace RoofingCRM.Controllers.Invites
{
    /// <summary>
    /// Sign-up invites. See <see cref="IInviteService"/>. Team endpoints are scoped like everything else:
    /// a reviewer sees and manages only invites for the companies they manage. The invitee endpoints
    /// (lookup, redeem) take the token in the body, never the URL, so it stays out of request logs.
    /// </summary>
    [Route("api/invites")]
    [Tags("Invites")]
    public class InvitesController(IInviteService inviteService) : ApiControllerBase
    {
        private readonly IInviteService _inviteService = inviteService;

        // ---------- team ----------

        [HttpPost]
        [Authorize(Policy = Policies.Team)]
        [EndpointSummary("Invite someone to sign up: a contractor into an existing or new company, or (admins) a team member.")]
        [ProducesResponseType<InviteResponseDTO>(StatusCodes.Status201Created)]
        public async Task<ActionResult> Create([FromBody] InviteRequestDTO request, CancellationToken token)
        {
            var result = await _inviteService.CreateAsync(request, UserId, Access, token);

            return result.IsOk
                ? Created($"/api/invites/{result.Value!.InvitationId}", result.Value)
                : InviteProblem(result.Outcome, result.Detail);
        }

        [HttpGet]
        [Authorize(Policy = Policies.Team)]
        [EndpointSummary("Open invites (not yet used or revoked), including expired ones that can be resent.")]
        public async Task<ActionResult<List<InviteResponseDTO>>> GetOpen(CancellationToken token) =>
            Ok(await _inviteService.GetOpenAsync(Access, token));

        [HttpPost("{invitationId:int}/resend")]
        [Authorize(Policy = Policies.Team)]
        [EndpointSummary("Email a new link with a fresh expiry. The previous link stops working.")]
        public async Task<ActionResult<InviteResponseDTO>> Resend([FromRoute, Required] int invitationId, CancellationToken token)
        {
            var result = await _inviteService.ResendAsync(invitationId, Access, token);

            return result.IsOk ? Ok(result.Value) : InviteProblem(result.Outcome, result.Detail);
        }

        [HttpDelete("{invitationId:int}")]
        [Authorize(Policy = Policies.Team)]
        [EndpointSummary("Revoke an open invite. Its link stops working.")]
        public async Task<ActionResult> Revoke([FromRoute, Required] int invitationId, CancellationToken token)
        {
            var result = await _inviteService.RevokeAsync(invitationId, UserId, Access, token);

            return result.IsOk ? NoContent() : InviteProblem(result.Outcome, result.Detail);
        }

        // ---------- invitee ----------

        [HttpPost("lookup")]
        [AllowAnonymous]
        [AllowUnprovisionedUser]   // the join page also checks the invite right after sign-up, before redeeming
        [EndpointSummary("For the join page: who invited you and to what. 404 if the link can no longer be used.")]
        public async Task<ActionResult<InviteLookupResponseDTO>> Lookup([FromBody] InviteTokenRequestDTO request, CancellationToken token)
        {
            var invite = await _inviteService.LookupAsync(request.Token, token);

            return invite is null
                ? InviteProblem(InviteOutcome.NotFound, "This invite link is invalid, has expired or has already been used. Ask for a new one.")
                : Ok(invite);
        }

        [HttpPost("redeem")]
        [AllowUnprovisionedUser]
        [EndpointSummary("After sign-up: claim the invite. Sets your role and company; then get a fresh access token.")]
        public async Task<ActionResult<RedeemInviteResponseDTO>> Redeem([FromBody] InviteTokenRequestDTO request, CancellationToken token)
        {
            var authId = User.FindFirstValue("sub");
            if (string.IsNullOrEmpty(authId))
                return InviteProblem(InviteOutcome.Forbidden, "Sign in before using the invite.");

            var result = await _inviteService.RedeemAsync(request.Token, authId, token);

            return result.IsOk ? Ok(result.Value) : InviteProblem(result.Outcome, result.Detail);
        }

        private ObjectResult InviteProblem(InviteOutcome outcome, string? detail) => Problem(detail, statusCode: outcome switch
        {
            InviteOutcome.NotFound => StatusCodes.Status404NotFound,
            InviteOutcome.Forbidden => StatusCodes.Status403Forbidden,
            InviteOutcome.Conflict => StatusCodes.Status409Conflict,
            InviteOutcome.Invalid => StatusCodes.Status400BadRequest,
            InviteOutcome.NotConfigured => StatusCodes.Status503ServiceUnavailable,
            InviteOutcome.ProviderFailed => StatusCodes.Status502BadGateway,
            _ => throw new InvalidOperationException($"Unexpected invite outcome {outcome}."),
        });
    }
}
