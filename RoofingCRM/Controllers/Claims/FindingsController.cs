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
    /// Team-only. Findings are editable until the claim is FindingsSent. Simple proc calls with no
    /// orchestration, so this uses the repository directly.
    /// </summary>
    [Route("api/claims/{claimId:int}/findings")]
    [Tags("Findings")]
    [Authorize(Policy = Policies.Team)]
    public class FindingsController(IFindingRepository findingRepository) : ApiControllerBase
    {
        private const string ManualSource = "Manual";

        private readonly IFindingRepository _findingRepository = findingRepository;

        [HttpPost]
        [EndpointSummary("Add a finding. The first one moves a New claim to InReview.")]
        [ProducesResponseType<CreatedIdResponseDTO>(StatusCodes.Status201Created)]
        public async Task<ActionResult> Create([FromRoute, Required] int claimId, [FromBody] FindingRequestDTO request, CancellationToken token)
        {
            var (result, findingId) = await _findingRepository.CreateAsync(claimId, UserId, request.ToFindingFields(), ManualSource, Access, token);

            return result == ProcResult.Ok
                ? Created($"/api/claims/{claimId}/findings/{findingId}", new CreatedIdResponseDTO(findingId))
                : ProcProblem(result, StateMessage(result));
        }

        [HttpPut("{findingId:int}")]
        public async Task<ActionResult> Update([FromRoute, Required] int claimId, [FromRoute, Required] int findingId,
            [FromBody] FindingRequestDTO request, CancellationToken token)
        {
            var result = await _findingRepository.UpdateAsync(findingId, claimId, UserId, request.ToFindingFields(), request.SortOrder, Access, token);

            return result == ProcResult.Ok ? NoContent() : ProcProblem(result, StateMessage(result));
        }

        [HttpDelete("{findingId:int}")]
        public async Task<ActionResult> Delete([FromRoute, Required] int claimId, [FromRoute, Required] int findingId, CancellationToken token)
        {
            var result = await _findingRepository.DeleteAsync(findingId, claimId, UserId, Access, token);

            return result == ProcResult.Ok ? NoContent() : ProcProblem(result, StateMessage(result));
        }

        private static string? StateMessage(ProcResult result) =>
            result == ProcResult.InvalidState ? "Findings can't be changed after they have been sent." : null;
    }
}
