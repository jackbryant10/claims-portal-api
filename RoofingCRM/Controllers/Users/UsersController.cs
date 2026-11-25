using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RoofingCRM.Auth;
using RoofingCRM.DataLayer.Interfaces.Users;
using RoofingCRM.DTO.Responses.Users;

namespace RoofingCRM.Controllers.Users
{
    [Route("api")]
    [Tags("Users")]
    public class UsersController(IAppUserRepository appUserRepository) : ApiControllerBase
    {
        private readonly IAppUserRepository _appUserRepository = appUserRepository;

        /// <summary>The signed-in user as the API sees them. The Angular app calls this after login.</summary>
        [HttpGet("me")]
        public ActionResult<MeResponseDTO> Me()
        {
            var user = CurrentUser;

            return Ok(new MeResponseDTO
            {
                UserId = user.UserId,
                Email = user.Email,
                DisplayName = user.DisplayName,
                Role = user.Role,
                ContractorId = user.ContractorId,
            });
        }

        [HttpGet("team-users")]
        [Authorize(Policy = Policies.Team)]
        [EndpointSummary("Reviewers and admins, for the assign dropdown.")]
        public async Task<ActionResult<List<TeamUserResponseDTO>>> GetTeam(CancellationToken token)
        {
            var users = await _appUserRepository.GetTeamAsync(token);

            return Ok(users.Select(u => new TeamUserResponseDTO
            {
                UserId = u.UserId,
                Email = u.Email,
                DisplayName = u.DisplayName,
                Role = u.Role,
            }).ToList());
        }
    }
}
