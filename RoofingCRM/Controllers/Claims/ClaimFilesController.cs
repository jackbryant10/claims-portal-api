using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RoofingCRM.Auth;
using RoofingCRM.DTO.Requests.Claims;
using RoofingCRM.DTO.Responses.Claims;
using RoofingCRM.Services.Interfaces.Claims;
using System.ComponentModel.DataAnnotations;

namespace RoofingCRM.Controllers.Claims
{
    /// <summary>
    /// Claim files. The bytes never pass through the API; see <see cref="IClaimFileService"/> for the
    /// three-step upload flow. Contractors only see their own company's claims (enforced by the procs
    /// through <see cref="ApiControllerBase.Access"/>).
    /// </summary>
    [Route("api/claims/{claimId:int}/files")]
    [Tags("Files")]
    public class ClaimFilesController(IClaimFileService claimFileService) : ApiControllerBase
    {
        private readonly IClaimFileService _claimFileService = claimFileService;

        [HttpPost]
        [EndpointSummary("Step 1: register a file and get a short-lived upload URL.")]
        public async Task<ActionResult<StartUploadResponseDTO>> StartUpload([FromRoute, Required] int claimId,
            [FromBody] StartUploadRequestDTO request, CancellationToken token)
        {
            var result = await _claimFileService.StartUploadAsync(claimId, Access, UserId, request, token);

            return result.IsOk ? Ok(result.Value) : ProcProblem(result);
        }

        [HttpPost("{claimFileId:int}/complete")]
        [EndpointSummary("Step 3: confirm the upload finished.")]
        public async Task<ActionResult> CompleteUpload([FromRoute, Required] int claimId, [FromRoute, Required] int claimFileId,
            CancellationToken token) =>
            NoContentOrProblem(await _claimFileService.CompleteUploadAsync(claimId, claimFileId, Access, UserId, token));

        [HttpGet("{claimFileId:int}/download")]
        [EndpointSummary("Get a short-lived download URL.")]
        [EndpointDescription("With inline=true the URL opens the file in the browser (for previews) instead of downloading it.")]
        public async Task<ActionResult<DownloadResponseDTO>> Download([FromRoute, Required] int claimId, [FromRoute, Required] int claimFileId,
            CancellationToken token, [FromQuery] bool inline = false)
        {
            var result = await _claimFileService.GetDownloadUrlAsync(claimId, claimFileId, Access, token, inline);

            return result.IsOk ? Ok(result.Value) : ProcProblem(result);
        }

        [HttpDelete("{claimFileId:int}")]
        [Authorize(Policy = Policies.Contractor)]
        [EndpointSummary("Remove a file (Draft or InfoRequested).")]
        public async Task<ActionResult> Delete([FromRoute, Required] int claimId, [FromRoute, Required] int claimFileId,
            CancellationToken token) =>
            NoContentOrProblem(await _claimFileService.DeleteAsync(claimId, claimFileId, ContractorId, UserId, token));
    }
}
