using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using RoofingCRM.Auth;
using RoofingCRM.DataLayer.Entities.Claims;
using RoofingCRM.DTO;
using RoofingCRM.DTO.Requests.Claims;
using RoofingCRM.DTO.Responses;
using RoofingCRM.DTO.Responses.Claims;
using RoofingCRM.Services.Interfaces.Claims;
using System.ComponentModel.DataAnnotations;

namespace RoofingCRM.Controllers.Claims
{
    /// <summary>
    /// /api/claims. Contractors and the team share the same routes. Reads are scoped by
    /// <see cref="ApiControllerBase.Access"/>, and each action is limited to the role that
    /// owns it. The contractor id always comes from the token, never from the request.
    /// </summary>
    [Route("api/claims")]
    [Tags("Claims")]
    public class ClaimsController(IClaimService claimService) : ApiControllerBase
    {
        private readonly IClaimService _claimService = claimService;

        // ---------- shared ----------

        [HttpGet]
        [EndpointSummary("Contractor: my company's claims. Team: the incoming queue (filters apply).")]
        [ProducesResponseType<List<ContractorClaimResponseDTO>>(StatusCodes.Status200OK)]
        [ProducesResponseType<List<TeamClaimResponseDTO>>(StatusCodes.Status200OK)]
        public async Task<ActionResult> GetList(
            [FromQuery] byte? statusId,
            [FromQuery] int? assignedToUserId,
            [FromQuery] int? contractorId,
            [FromQuery, MaxLength(100, ErrorMessage = ValidationMessages.MaxLength)] string? search,
            CancellationToken token)
        {
            if (CurrentUser.IsContractor)
            {
                var mine = await _claimService.GetListForContractorAsync(ContractorId, token);
                return Ok(mine.Select(c => c.ToResponseDTO()).ToList());
            }

            var filter = new TeamClaimFilter
            {
                StatusId = statusId,
                AssignedToUserId = assignedToUserId,
                ContractorId = contractorId,
                Search = search,
            };
            var queue = await _claimService.GetListForTeamAsync(filter, Access, token);
            return Ok(queue.Select(c => c.ToResponseDTO()).ToList());
        }

        [HttpGet("{claimId:int}")]
        [EndpointSummary("Claim detail. Findings are hidden from contractors until sent.")]
        public async Task<ActionResult<ClaimDetailResponseDTO>> GetById([FromRoute, Required] int claimId, CancellationToken token)
        {
            var detail = await _claimService.GetByIdAsync(claimId, Access, token);

            return detail is null
                ? ProcProblem(DataLayer.ProcResult.NotFound, "Claim not found.")
                : Ok(detail.ToResponseDTO());
        }

        // ---------- contractor ----------

        [HttpPost]
        [Authorize(Policy = Policies.Contractor)]
        [EndpointSummary("Create a draft claim, then upload files against it.")]
        [ProducesResponseType<CreatedIdResponseDTO>(StatusCodes.Status201Created)]
        public async Task<ActionResult> Create([FromBody] ClaimDetailsRequestDTO request, CancellationToken token)
        {
            var result = await _claimService.CreateAsync(ContractorId, UserId, request, token);

            return result.IsOk
                ? Created($"/api/claims/{result.Value}", new CreatedIdResponseDTO(result.Value))
                : ProcProblem(result);
        }

        [HttpPut("{claimId:int}")]
        [Authorize(Policy = Policies.Contractor)]
        [EndpointSummary("Edit the claim header (Draft or InfoRequested).")]
        public async Task<ActionResult> UpdateDetails([FromRoute, Required] int claimId, [FromBody] ClaimDetailsRequestDTO request, CancellationToken token) =>
            NoContentOrProblem(await _claimService.UpdateDetailsAsync(claimId, ContractorId, request, token));

        [HttpDelete("{claimId:int}")]
        [Authorize(Policy = Policies.Contractor)]
        [EndpointSummary("Delete a draft.")]
        public async Task<ActionResult> DeleteDraft([FromRoute, Required] int claimId, CancellationToken token) =>
            NoContentOrProblem(await _claimService.DeleteDraftAsync(claimId, ContractorId, token));

        [HttpPost("{claimId:int}/submit")]
        [Authorize(Policy = Policies.Contractor)]
        [EndpointSummary("Draft -> Submitted. Needs an estimate and at least one photo; the Eagle report and links are optional.")]
        public async Task<ActionResult> Submit([FromRoute, Required] int claimId, CancellationToken token) =>
            NoContentOrProblem(await _claimService.SubmitAsync(claimId, ContractorId, UserId, token));

        [HttpPost("{claimId:int}/provide-info")]
        [Authorize(Policy = Policies.Contractor)]
        [EndpointSummary("InfoRequested -> InReview.")]
        public async Task<ActionResult> ProvideInfo([FromRoute, Required] int claimId, [FromBody] ProvideInfoRequestDTO request, CancellationToken token) =>
            NoContentOrProblem(await _claimService.ProvideInfoAsync(claimId, ContractorId, UserId, request.Message, token));

        // ---------- team ----------

        [HttpPost("{claimId:int}/assign")]
        [Authorize(Policy = Policies.Team)]
        [EndpointSummary("Assign or unassign a reviewer. Picking up a New claim moves it to InReview.")]
        public async Task<ActionResult> Assign([FromRoute, Required] int claimId, [FromBody] AssignRequestDTO request, CancellationToken token) =>
            NoContentOrProblem(await _claimService.AssignAsync(claimId, request.AssignedToUserId, UserId, Access, token));

        [HttpPost("{claimId:int}/request-info")]
        [Authorize(Policy = Policies.Team)]
        [EndpointSummary("Ask the contractor for more information.")]
        public async Task<ActionResult> RequestInfo([FromRoute, Required] int claimId, [FromBody] RequestInfoRequestDTO request, CancellationToken token) =>
            NoContentOrProblem(await _claimService.RequestInfoAsync(claimId, UserId, request.Message!, Access, token));

        [HttpPost("{claimId:int}/send-findings")]
        [Authorize(Policy = Policies.Team)]
        [EndpointSummary("Finalize findings and notify the contractor.")]
        public async Task<ActionResult> SendFindings([FromRoute, Required] int claimId, CancellationToken token) =>
            NoContentOrProblem(await _claimService.SendFindingsAsync(claimId, UserId, Access, token));
    }
}
