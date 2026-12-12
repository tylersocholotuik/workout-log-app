using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkoutLogAPI.Constants;
using WorkoutLogAPI.DTOs.Auth;
using WorkoutLogAPI.DTOs.Users;
using WorkoutLogAPI.Extensions;
using WorkoutLogAPI.Models;
using WorkoutLogAPI.Services;

namespace WorkoutLogAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController(
    JwtService jwtService,
    AuthService authService,
    UserService userService) : ControllerBase
{
    private string UserId => this.GetUserId();

    [HttpPost("register")]
    public async Task<ActionResult<AuthResponse>> Register([FromBody] RegisterRequest request)
    {
        var user = await authService.CreateUserAsync(
            request.Email, request.FirstName, request.LastName, request.DisplayName, request.Password);

        var token = jwtService.GenerateToken(user);

        Response.Cookies.Append(AppConstants.Auth.TokenCookieName, token, jwtService.BuildAuthCookieOptions());

        return Ok(new AuthResponse(UserDto.FromUser(user)));
    }

    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login([FromBody] LoginRequest request)
    {
        User user;
        try
        {
            user = await authService.AuthenticateUserAsync(request.Email, request.Password);
        }
        catch (InvalidOperationException ex)
        {
            // Login failures (wrong credentials, locked account) are 401 Unauthorized rather
            // than the 400 Bad Request the global handler maps InvalidOperationException to
            // elsewhere - kept as a local catch since it's a deliberate, endpoint-specific
            // exception to the generic mapping, not something the handler can express.
            return Unauthorized(new { error = ex.Message });
        }

        var token = jwtService.GenerateToken(user);

        Response.Cookies.Append(AppConstants.Auth.TokenCookieName, token, jwtService.BuildAuthCookieOptions());

        return Ok(new AuthResponse(UserDto.FromUser(user)));
    }

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        string? token = Request.Cookies[AppConstants.Auth.TokenCookieName];

        if (string.IsNullOrEmpty(token))
        {
            return BadRequest(new { error = "No token provided" });
        }

        var revoked = await jwtService.RevokeTokenAsync(token);
        if (!revoked)
        {
            return BadRequest(new { error = "Invalid token" });
        }

        Response.Cookies.Delete(AppConstants.Auth.TokenCookieName);

        return Ok(new { message = "Logged out successfully" });
    }

    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request)
    {
        await authService.GenerateAndSendPasswordResetTokenAsync(request.Email);
        return Ok(new { message = "Password reset email sent successfully" });
    }

    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request)
    {
        await authService.ResetPasswordAsync(request.NewPassword, request.Token);
        return Ok(new { message = "Password has been reset successfully" });
    }

    [Authorize]
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
    {
        await userService.ChangePasswordAsync(UserId, request.CurrentPassword, request.NewPassword);
        return Ok(new { message = "Password changed successfully" });
    }
}
