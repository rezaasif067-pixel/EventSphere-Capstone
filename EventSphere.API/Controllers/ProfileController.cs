
using System.Security.Claims;
using EventSphere.API.DTOs;
using EventSphere.API.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace EventSphere.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ProfileController : ControllerBase
{
    private readonly UserManager<User> _userManager;

    public ProfileController(UserManager<User> userManager)
    {
        _userManager = userManager;
    }

    // GET CURRENT USER PROFILE
    [HttpGet]
    public async Task<IActionResult> GetProfile()
    {
        var user = await _userManager.GetUserAsync(User);

        if (user == null)
            return Unauthorized(new { message = "User not found." });

        return Ok(new
        {
            user.Id,
            user.FullName,
            user.Email,
            user.UserName,
            user.Role,
            user.CreatedAt
        });
    }

    // UPDATE CURRENT USER PROFILE
    [HttpPut("update")]
    public async Task<IActionResult> UpdateProfile(
        [FromBody] UpdateProfileDto dto)
    {
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);

        var user = await _userManager.GetUserAsync(User);

        if (user == null)
            return Unauthorized(new { message = "User not found." });

        if (string.IsNullOrWhiteSpace(dto.FullName))
        {
            return BadRequest(new
            {
                message = "Full name is required."
            });
        }

        var requestedEmail = dto.Email.Trim();

        // Email changes require a separate verification workflow.
        // Until that workflow exists, retain the registered email.
        if (!string.Equals(
            user.Email,
            requestedEmail,
            StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest(new
            {
                message = "Email changes are disabled until email verification is configured."
            });
        }

        user.FullName = dto.FullName.Trim();

        var result = await _userManager.UpdateAsync(user);

        if (!result.Succeeded)
        {
            return BadRequest(new
            {
                message = "Profile update failed.",
                errors = result.Errors.Select(e => e.Description)
            });
        }

        return Ok(new
        {
            message = "Profile updated successfully.",
            profile = new
            {
                user.Id,
                user.FullName,
                user.Email,
                user.Role,
                user.CreatedAt
            }
        });
    }
}
