using InsightHub.Application.ViewModels;

namespace InsightHub.Application.Interfaces;

public interface IAccountService
{
    Task<AuthResponseViewModel> RegisterAsync(RegisterViewModel model);
    Task<AuthResponseViewModel> LoginAsync(LoginViewModel model);
    /// <summary>Ends every session of this user, on all devices.</summary>
    Task LogoutAsync(string userId);
    Task<bool> EmailExistsAsync(string email);
    Task<(bool Success, UserProfileViewModel? Profile, IEnumerable<string>? Errors)> UpdateProfileAsync(string userId, UpdateProfileViewModel profile);
    Task<(bool Success, bool NotFound, bool Unauthorized, IEnumerable<string>? Errors)> DeleteAccountAsync(string? userId, string password);
    Task<AuthResponseViewModel> ChangePasswordAsync(string userId, ChangePasswordViewModel model);
    Task ResetPasswordAsync(ResetPasswordViewModel model);
    Task<UserProfileViewModel?> GetProfileAsync(string userId);
    Task<(bool Success, string? Error)> RequestOtpAsync(string email);
    /// <summary>Returns a one-time token that proves the email was verified, or null if the code is wrong.</summary>
    string? VerifyOtp(string email, string otp);
}
