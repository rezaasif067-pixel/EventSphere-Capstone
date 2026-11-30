
using EventSphere.API.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace EventSphere.API.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize(Roles = RoleConstants.SuperAdmin)]
public class AdminController : ControllerBase
{
    private readonly UserManager<User> _userManager;

    public AdminController(UserManager<User> userManager)
    {
        _userManager = userManager;
    }

    // ASSIGN OR CHANGE USER ROLE
    [HttpPost("assign-role")]
    public async Task<IActionResult> AssignRole(
        [FromQuery] string email,
        [FromQuery] string role)
    {
        if (string.IsNullOrWhiteSpace(email))
            return BadRequest(new { message = "Email is required." });

        if (string.IsNullOrWhiteSpace(role))
            return BadRequest(new { message = "Role is required." });

        var validRoles = new[]
        {
            RoleConstants.SuperAdmin,
            RoleConstants.EventOrganiser,
            RoleConstants.Participant
        };

        role = role.Trim();

        if (!validRoles.Contains(role, StringComparer.OrdinalIgnoreCase))
        {
            return BadRequest(new { message = "Invalid role." });
        }

        role = validRoles.First(r =>
            r.Equals(role, StringComparison.OrdinalIgnoreCase));

        var user = await _userManager.FindByEmailAsync(email.Trim());

        if (user == null)
            return NotFound(new { message = "User not found." });

        var currentRoles = await _userManager.GetRolesAsync(user);

        if (currentRoles.Count == 1 && currentRoles.Contains(role))
        {
            return Ok(new
            {
                message = "User already has this role.",
                email = user.Email,
                role
            });
        }

        // Prevent removing the last SuperAdmin.
        if (currentRoles.Contains(RoleConstants.SuperAdmin)
            && role != RoleConstants.SuperAdmin)
        {
            var superAdmins = await _userManager
                .GetUsersInRoleAsync(RoleConstants.SuperAdmin);

            if (superAdmins.Count <= 1)
            {
                return BadRequest(new
                {
                    message = "The last SuperAdmin role cannot be removed."
                });
            }
        }

        // Remove old roles before assigning the new primary role.
        if (currentRoles.Count > 0)
        {
            var removeResult = await _userManager
                .RemoveFromRolesAsync(user, currentRoles);

            if (!removeResult.Succeeded)
            {
                return BadRequest(new
                {
                    message = "Could not remove existing roles.",
                    errors = removeResult.Errors.Select(e => e.Description)
                });
            }
        }

        var addResult = await _userManager.AddToRoleAsync(user, role);

        if (!addResult.Succeeded)
        {
            return BadRequest(new
            {
                message = "Could not assign the requested role.",
                errors = addResult.Errors.Select(e => e.Description)
            });
        }

        // Keep the custom User.Role field synchronized.
        user.Role = role;

        var updateResult = await _userManager.UpdateAsync(user);

        if (!updateResult.Succeeded)
        {
            return BadRequest(new
            {
                message = "Role was assigned but user profile update failed.",
                errors = updateResult.Errors.Select(e => e.Description)
            });
        }

        return Ok(new
        {
            message = "User role updated successfully.",
            email = user.Email,
            role
        });
    }
}
