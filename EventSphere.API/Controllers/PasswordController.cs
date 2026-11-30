
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using EventSphere.API.DTOs;
using EventSphere.API.Models;

namespace EventSphere.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PasswordController : ControllerBase
{
    private readonly UserManager<User> _userManager;
    private readonly IWebHostEnvironment _environment;

    public PasswordController(UserManager<User> userManager, IWebHostEnvironment environment)
    {
        _userManager = userManager;
        _environment = environment;
    }

    // Forgot Password
    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordDto dto)
    {
        var user = await _userManager.FindByEmailAsync(dto.Email);

        if (user == null)
            return Ok(new { message = "If the account exists, a reset request can be processed." });

        var token = await _userManager.GeneratePasswordResetTokenAsync(user);

        // This project has no email provider configured. Never expose reset tokens outside Development.
        if (!_environment.IsDevelopment())
        {
            return Ok(new
            {
                message = "If the account exists, a password reset link will be sent when email delivery is configured."
            });
        }

        return Ok(new
        {
            message = "Development reset token generated.",
            email = user.Email,
            resetToken = token
        });
    }

    // Reset Password
    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(ResetPasswordDto dto)
    {
        var user = await _userManager.FindByEmailAsync(dto.Email);

        if (user == null)
            return BadRequest("Invalid password reset request.");

        var result = await _userManager.ResetPasswordAsync(
            user,
            dto.Token,
            dto.NewPassword
        );

        if (!result.Succeeded)
            return BadRequest(result.Errors);

        return Ok(new
        {
            message = "Password reset successfully."
        });
    }
}
