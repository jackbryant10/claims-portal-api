using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RoofingCRM.Auth;
using RoofingCRM.DataLayer;
using RoofingCRM.DataLayer.Interfaces.Contractors;
using RoofingCRM.DTO.Requests.Contractors;
using RoofingCRM.DTO.Responses;
using RoofingCRM.DTO.Responses.Contractors;
using System.ComponentModel.DataAnnotations;

namespace RoofingCRM.Controllers.Contractors
{
    /// <summary>
    /// Contractor companies. The team can read them (filters, claim headers): a reviewer sees only the
    /// companies they manage, an admin sees all. Only admins can change them or reassign them. Users are
    /// linked to a company in Auth0 app_metadata (contractorId), not here.
    /// </summary>
    [Route("api/contractors")]
    [Tags("Contractors")]
    [Authorize(Policy = Policies.Team)]
    public class ContractorsController(IContractorRepository contractorRepository) : ApiControllerBase
    {
        private readonly IContractorRepository _contractorRepository = contractorRepository;

        [HttpGet]
        public async Task<ActionResult<List<ContractorResponseDTO>>> GetAll([FromQuery] bool includeInactive, CancellationToken token)
        {
            var contractors = await _contractorRepository.GetAllAsync(includeInactive, Access, token);

            return Ok(contractors.Select(c => c.ToResponseDTO()).ToList());
        }

        [HttpGet("{contractorId:int}")]
        public async Task<ActionResult<ContractorResponseDTO>> GetById([FromRoute, Required] int contractorId, CancellationToken token)
        {
            var contractor = await _contractorRepository.GetByIdAsync(contractorId, Access, token);

            return contractor is null
                ? ProcProblem(ProcResult.NotFound, "Contractor not found.")
                : Ok(contractor.ToResponseDTO());
        }

        [HttpPost]
        [Authorize(Policy = Policies.Admin)]
        [ProducesResponseType<CreatedIdResponseDTO>(StatusCodes.Status201Created)]
        public async Task<ActionResult> Create([FromBody] ContractorRequestDTO request, CancellationToken token)
        {
            var (result, contractorId) = await _contractorRepository.CreateAsync(request.Name, request.Email, request.Phone,
                request.AccountManagerUserId, token);

            return result == ProcResult.Ok
                ? Created($"/api/contractors/{contractorId}", new CreatedIdResponseDTO(contractorId))
                : ProcProblem(result, result == ProcResult.ValidationFailed && request.AccountManagerUserId is not null
                    ? AccountManagerInvalid
                    : null);
        }

        [HttpPut("{contractorId:int}")]
        [Authorize(Policy = Policies.Admin)]
        public async Task<ActionResult> Update([FromRoute, Required] int contractorId, [FromBody] ContractorRequestDTO request, CancellationToken token)
        {
            var result = await _contractorRepository.UpdateAsync(contractorId, request.Name, request.Email, request.Phone, request.IsActive, token);

            return result == ProcResult.Ok ? NoContent() : ProcProblem(result, "Contractor not found.");
        }

        [HttpPut("{contractorId:int}/account-manager")]
        [Authorize(Policy = Policies.Admin)]
        [EndpointSummary("Hand the company, and all its claims, to another team member (null = unassigned).")]
        public async Task<ActionResult> SetAccountManager([FromRoute, Required] int contractorId,
            [FromBody] SetAccountManagerRequestDTO request, CancellationToken token)
        {
            var result = await _contractorRepository.SetAccountManagerAsync(contractorId, request.AccountManagerUserId, UserId, token);

            return result switch
            {
                ProcResult.Ok => NoContent(),
                ProcResult.NotFound => ProcProblem(result, "Contractor not found."),
                _ => ProcProblem(result, AccountManagerInvalid),
            };
        }

        private const string AccountManagerInvalid = "The account manager must be an active reviewer or admin.";
    }
}
