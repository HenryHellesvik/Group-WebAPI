using Bruktborsen.Api.DTOs.Auth;
using Bruktborsen.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Bruktborsen.Api.Controllers;

// /register og /login kommer fra MapIdentityApi. Denne controlleren legger bare til /me.
[ApiController]
[Route("api/auth")]
[Authorize]
public class AuthController(UserManager<ApplicationUser> userManager) : ControllerBase
{
    // GET /api/auth/me
    [HttpGet("me")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<UserInfoDto>> Me()
    {
        var user = await userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        return Ok(await ToDtoAsync(user));
    }

    // PUT /api/auth/me
    // MapIdentityApi sin /register tar bare e-post og passord,
    [HttpPut("me")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<UserInfoDto>> UpdateMe(UpdateProfileDto dto)
    {
        var user = await userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        user.FullName = dto.FullName.Trim();
        var result = await userManager.UpdateAsync(user);
        if (!result.Succeeded)
            return Problem(detail: "Kunne ikke oppdatere profilen.", statusCode: StatusCodes.Status400BadRequest);

        return Ok(await ToDtoAsync(user));
    }

    private async Task<UserInfoDto> ToDtoAsync(ApplicationUser user) => new()
    {
        Id = user.Id,
        Email = user.Email ?? string.Empty,
        FullName = user.FullName,
        Roles = (await userManager.GetRolesAsync(user)).ToList()
    };
}