using InsightHub.Application;
using InsightHub.Application.Interfaces;
using InsightHub.Application.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;

namespace InsightHub.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[EnableRateLimiting(RateLimitPolicies.Account)]
public class AccountController : ControllerBase
{
    private readonly IAccountService _accountService;
    private readonly ILogger<AccountController> _logger;

    public AccountController(IAccountService accountService, ILogger<AccountController> logger)
    {
        _accountService = accountService;
        _logger = logger;
    }

    [HttpPost("register")]
    [EnableRateLimiting(RateLimitPolicies.Anonymous)]
    [AllowAnonymous]
    public async Task<IActionResult> Register([FromBody] RegisterViewModel model)
    {
        try
        {
            var result = await _accountService.RegisterAsync(model);
            return Ok(result);
        }
        catch (RequestRejectedException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("login")]
    [EnableRateLimiting(RateLimitPolicies.Anonymous)]
    [AllowAnonymous]
    public async Task<IActionResult> Login([FromBody] LoginViewModel model)
    {
        try
        {
            var result = await _accountService.LoginAsync(model);
            return Ok(result);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Unauthorized(new { message = ex.Message });
        }
    }

    [Authorize]
    [DisableRateLimiting]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await _accountService.LogoutAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        return Ok(new { message = "Logged out successfully" });
    }

    [EnableRateLimiting(RateLimitPolicies.EmailCheck)]
    [HttpPost("EmailExistance")]
    public async Task<IActionResult> EmailExists([FromBody] EmailCheckRequest request)
    {
        var exists = await _accountService.EmailExistsAsync(request.Email);
        if (!exists)
        {
            return NotFound(new { message = "This email doesn't exist." });
        }

        return Ok(new { message = "Account exists" });
    }

    [Authorize]
    [HttpGet("profile")]
    public async Task<IActionResult> Profile()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        var profile = await _accountService.GetProfileAsync(userId);
        if (profile == null)
        {
            return NotFound(new { message = "User not found" });
        }

        return Ok(profile);
    }

    [Authorize]
    [HttpPut("UpdateProfile")]
    public async Task<IActionResult> UpdateProfile([FromBody] UpdateProfileViewModel profile)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        var (success, userProfile, errors) = await _accountService.UpdateProfileAsync(userId!, profile);

        if (userProfile == null && errors == null)
            return NotFound(new { message = "User not found" });

        if (!success)
            return ApiErrors.Invalid(errors!.ToList());

        return Ok(userProfile);
    }

    [Authorize]
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordViewModel model)
    {
        try
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return Ok(await _accountService.ChangePasswordAsync(userId!, model));
        }
        catch (RequestRejectedException ex)
        {
            // Not 401: the mobile app signs the user out on every 401.
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("reset-password")]
    [EnableRateLimiting(RateLimitPolicies.Anonymous)]
    [AllowAnonymous]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordViewModel model)
    {
        try
        {
            await _accountService.ResetPasswordAsync(model);
            return Ok(new { message = "Password reset successfully. Please sign in." });
        }
        catch (RequestRejectedException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [Authorize]
    [HttpDelete("DeleteAccount")]
    public async Task<IActionResult> DeleteAccount([FromBody] DeleteAccountViewModel model)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        try
        {
            var (success, notFound, unauthorized, errors) = await _accountService.DeleteAccountAsync(userId, model.Password);

            if (unauthorized) return Unauthorized();
            if (notFound) return NotFound(new { message = "User not found" });
            if (!success) return ApiErrors.Invalid(errors!.ToList());

            return Ok(new { message = "Account deleted successfully" });
        }
        catch (RequestRejectedException ex)
        {
            // Not 401: the mobile app signs the user out on every 401.
            return BadRequest(new { message = ex.Message });
        }
    }


    [HttpPost("send-otp")]
    [EnableRateLimiting(RateLimitPolicies.Anonymous)]
    [AllowAnonymous]
    public async Task<IActionResult> SendOTP([FromBody] SendOtpRequest request)
    {
        try
        {
            var (success, error) = await _accountService.RequestOtpAsync(request.Email);
            if (!success)
                return StatusCode(StatusCodes.Status429TooManyRequests, new { message = error });
        }
        catch (EmailNotSentException ex)
        {
            _logger.LogError(ex, "A verification code could not be sent");
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { message = "We could not send the email right now. Please try again in a moment." });
        }

        return Ok(new { message = "If this email is registered, an OTP has been sent." });
    }

    [HttpPost("verify-otp")]
    [EnableRateLimiting(RateLimitPolicies.Anonymous)]
    [AllowAnonymous]
    public IActionResult VerifyOtp([FromBody] VerifyOTPVM model)
    {
        var verificationToken = _accountService.VerifyOtp(model.Email, model.Otp);
        if (verificationToken == null)
            return BadRequest(new { message = "Invalid or expired OTP." });

        return Ok(new { message = "OTP verified successfully.", verificationToken });
    }

}
