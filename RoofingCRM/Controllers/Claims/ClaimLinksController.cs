using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RoofingCRM.Auth;
using RoofingCRM.DataLayer;
using RoofingCRM.DataLayer.Interfaces.Claims;
using RoofingCRM.DTO.Requests.Claims;
using RoofingCRM.DTO.Responses;
using System.ComponentModel.DataAnnotations;

namespace RoofingCRM.Controllers.Claims
{
    /// <summary>
    /// Web links a contractor attaches to their claim (shared PDFs, photo albums). Read with the claim
    /// detail. Contractor only, while the claim is a draft or more information has been requested.
    /// </summary>
    [Route("api/claims/{claimId:int}/links")]
    [Tags("Links")]
    [Authorize(Policy = Policies.Contractor)]
    public class ClaimLinksController(IClaimLinkRepository linkRepository) : ApiControllerBase
    {
        private readonly IClaimLinkRepository _linkRepository = linkRepository;

        [HttpPost]
        [EndpointSummary("Attach a web link (http/https) to a Draft or InfoRequested claim.")]
        [ProducesResponseType<CreatedIdResponseDTO>(StatusCodes.Status201Created)]
        public async Task<ActionResult> Create([FromRoute, Required] int claimId, [FromBody] ClaimLinkRequestDTO request, CancellationToken token)
        {
            var (result, linkId) = await _linkRepository.CreateAsync(claimId, ContractorId, UserId, request.Url.Trim(),
                string.IsNullOrWhiteSpace(request.Label) ? null : request.Label.Trim(), token);

            return result == ProcResult.Ok
                ? Created($"/api/claims/{claimId}/links/{linkId}", new CreatedIdResponseDTO(linkId))
                : ProcProblem(result, result switch
                {
                    ProcResult.InvalidState => "Links can't be added to this claim in its current status.",
                    ProcResult.ValidationFailed => "A claim can have up to 50 links.",
                    _ => null,
                });
        }

        [HttpDelete("{claimLinkId:int}")]
        [EndpointSummary("Remove a link (Draft or InfoRequested).")]
        public async Task<ActionResult> Delete([FromRoute, Required] int claimId, [FromRoute, Required] int claimLinkId,
            CancellationToken token)
        {
            var result = await _linkRepository.DeleteAsync(claimLinkId, claimId, ContractorId, UserId, token);

            return result == ProcResult.Ok
                ? NoContent()
                : ProcProblem(result, result == ProcResult.InvalidState
                    ? "Links can't be removed from this claim in its current status."
                    : null);
        }
    }
}
