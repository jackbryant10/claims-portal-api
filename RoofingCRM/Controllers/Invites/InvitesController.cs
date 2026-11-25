using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RoofingCRM.Auth;
using RoofingCRM.DTO.Requests.Invites;
using RoofingCRM.DTO.Responses.Invites;
using RoofingCRM.Services.Interfaces.Invites;
using RoofingCRM.Services.Invites;

namespace RoofingCRM.Controllers.Invites
{
    /// <summary>Admin-only onboarding. See <see cref="IInviteService"/>.</summary>
    [Route("api/invites")]
    [Tags("Invites")]
    [Authorize(Policy = Policies.Admin)]
    public class InvitesController(IInviteService inviteService) : ApiControllerBase
    {
        private readonly IInviteService _inviteService = inviteService;

        [HttpPost]
        [EndpointSummary("Create a user and email them a link to set their password.")]
        [ProducesResponseType<InviteResponseDTO>(StatusCodes.Status201Created)]
        public async Task<ActionResult> Invite([FromBody] InviteRequestDTO request, CancellationToken token)
        {
            var result = await _inviteService.InviteAsync(request, token);

            return result.Outcome == InviteOutcome.Sent
                ? StatusCode(StatusCodes.Status201Created, result.Response)
                : InviteProblem(result);
        }

        [HttpPost("resend")]
        [EndpointSummary("Email a fresh set-password link (e.g. the first one expired).")]
        public async Task<ActionResult<InviteResponseDTO>> Resend([FromBody] ResendInviteRequestDTO request, CancellationToken token)
        {
            var result = await _inviteService.ResendAsync(request.Email, token);

            return result.Outcome == InviteOutcome.Sent ? Ok(result.Response) : InviteProblem(result);
        }

        private ObjectResult InviteProblem(InviteResult result) => Problem(result.Detail, statusCode: result.Outcome switch
        {
            InviteOutcome.NotConfigured => StatusCodes.Status503ServiceUnavailable,
            InviteOutcome.InvalidContractor => StatusCodes.Status400BadRequest,
            InviteOutcome.AlreadyExists => StatusCodes.Status409Conflict,
            InviteOutcome.UserNotFound => StatusCodes.Status404NotFound,
            InviteOutcome.ProviderFailed => StatusCodes.Status502BadGateway,
            _ => throw new InvalidOperationException($"Unexpected invite outcome {result.Outcome}."),
        });
    }
}
