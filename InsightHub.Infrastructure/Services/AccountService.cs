using InsightHub.Application;
using InsightHub.Application.Interfaces;
using InsightHub.Application.ViewModels;
using InsightHub.Domain.Entities;
using InsightHub.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Runtime.CompilerServices;
using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace InsightHub.Infrastructure.Services;

public class AccountService : IAccountService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IConfiguration _configuration;
    private readonly IMemoryCache _cache;
    private const string OtpPrefix = "otp_";
    private const int OtpLifetimeMinutes = 5;
    private const int MaxFailedAttemptsPerIp = 5;
    private const int MaxFailedAttemptsPerCode = 20;
    private const string OtpRequestsPrefix = "otp_requests_";
    private const int MaxOtpRequests = 3;
    private const int OtpRequestWindowMinutes = 15;
    private const string VerifiedEmailPrefix = "verified_";
    private const int VerifiedEmailLifetimeMinutes = 30;
    private static readonly object OtpRequestsLock = new();
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly AppDbContext _db;
    private readonly IEmailSender _emailSender;

    public AccountService(
        IMemoryCache cache,
        UserManager<ApplicationUser> userManager,
        IConfiguration configuration,
        IHttpContextAccessor httpContextAccessor,
        AppDbContext db,
        IEmailSender emailSender)
    {
        _cache = cache;
        _userManager = userManager;
        _configuration = configuration;
        _httpContextAccessor = httpContextAccessor;
        _db = db;
        _emailSender = emailSender;
    }

    public async Task<AuthResponseViewModel> RegisterAsync(RegisterViewModel model)
    {
        var verifiedKey = GetVerifiedEmailKey(model.Email, model.VerificationToken);

        var existingEmail = await _userManager.FindByEmailAsync(model.Email);
        if (existingEmail != null)
        {
            throw new RequestRejectedException("Email already exists");
        }

        if (model.IsEmployed && !model.TrackId.HasValue)
        {
            throw new RequestRejectedException("TrackId is required for employed users.");
        }

        if (model.IsEmployed && !await _db.Tracks.AnyAsync(t => t.Id == model.TrackId))
        {
            throw new RequestRejectedException("The selected track does not exist.");
        }

        var user = new ApplicationUser
        {
            Email = model.Email,
            UserName = model.Email,
            EmailConfirmed = true,
            FirstName = model.FirstName,
            LastName = model.LastName,
            Gender = model.Gender,
            BirthDate = model.BirthDate,
            Collage = model.Collage,
            IsEmployed = model.IsEmployed,
            TrackId = model.IsEmployed ? model.TrackId : null,
            YearsExperience = model.IsEmployed ? (model.YearsExperience ?? 0) : 0
        };

        var result = await _userManager.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            var errors = string.Join("; ", result.Errors.Select(e => e.Description));
            throw new RequestRejectedException(errors);
        }

        _cache.Remove(verifiedKey);

        return CreateAuthResponse(user, "User registered successfully");
    }

    public async Task<AuthResponseViewModel> LoginAsync(LoginViewModel model)
    {
        var user = await _userManager.FindByEmailAsync(model.Email)
            ?? await _userManager.FindByNameAsync(model.Email);

        // One message for every case, so it does not reveal which emails are registered or locked.
        if (user == null || !await CheckPasswordWithLockoutAsync(user, model.Password))
        {
            throw new UnauthorizedAccessException(
                "Invalid email or password. After several failed attempts, please wait 5 minutes before trying again.");
        }

        return CreateAuthResponse(user, string.Empty);
    }

    public async Task LogoutAsync(string userId)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user != null)
            await _userManager.UpdateSecurityStampAsync(user);
    }

    public async Task<AuthResponseViewModel> ChangePasswordAsync(string userId, ChangePasswordViewModel model)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null || !await CheckPasswordWithLockoutAsync(user, model.CurrentPassword))
            throw new RequestRejectedException(WrongPasswordMessage);

        // Also changes the security stamp, so the caller needs the new token returned here.
        ThrowIfFailed(await _userManager.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword));

        return CreateAuthResponse(user, "Password changed successfully");
    }

    public async Task ResetPasswordAsync(ResetPasswordViewModel model)
    {
        var verifiedKey = GetVerifiedEmailKey(model.Email, model.VerificationToken);

        // The caller has proved that the email is theirs, so it is safe to say that it has no account.
        var user = await _userManager.FindByEmailAsync(model.Email)
            ?? throw new RequestRejectedException("There is no account with this email.");

        var resetToken = await _userManager.GeneratePasswordResetTokenAsync(user);
        ThrowIfFailed(await _userManager.ResetPasswordAsync(user, resetToken, model.NewPassword));
        _cache.Remove(verifiedKey);

        await _userManager.SetLockoutEndDateAsync(user, null);
        await _userManager.ResetAccessFailedCountAsync(user);
    }

    private const string WrongPasswordMessage =
        "The password is not correct. After several failed attempts, please wait 5 minutes before trying again.";

    // Users share these locks by hash, so the number of locks stays fixed.
    private static readonly SemaphoreSlim[] PasswordCheckLocks =
        Enumerable.Range(0, 256).Select(_ => new SemaphoreSlim(1, 1)).ToArray();

    /// <summary>
    /// Checks one password at a time per user. Otherwise a burst of parallel guesses would all be checked
    /// before the first failure is counted. This works within one server process.
    /// </summary>
    private async Task<bool> CheckPasswordWithLockoutAsync(ApplicationUser user, string password)
    {
        var userLock = PasswordCheckLocks[(uint)user.Id.GetHashCode() % PasswordCheckLocks.Length];
        await userLock.WaitAsync();
        try
        {
            // The failure count may have changed while waiting.
            await _db.Entry(user).ReloadAsync();
            if (await _userManager.IsLockedOutAsync(user))
                return false;

            if (!await _userManager.CheckPasswordAsync(user, password))
            {
                await _userManager.AccessFailedAsync(user);
                return false;
            }

            await _userManager.ResetAccessFailedCountAsync(user);
            return true;
        }
        finally
        {
            userLock.Release();
        }
    }

    private static void ThrowIfFailed(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new RequestRejectedException(string.Join(" ", result.Errors.Select(e => e.Description)));
    }

    /// <summary>Returns the cache key of a token from verify-otp, or throws if it does not belong to this email.</summary>
    private string GetVerifiedEmailKey(string email, string verificationToken)
    {
        var key = VerifiedEmailPrefix + verificationToken;
        if (!_cache.TryGetValue(key, out string? verifiedEmail)
            || !string.Equals(verifiedEmail, email, StringComparison.OrdinalIgnoreCase))
        {
            throw new RequestRejectedException("Email is not verified. Please request a new code.");
        }

        return key;
    }

    public async Task<bool> EmailExistsAsync(string email)
    {
        var user = await _userManager.FindByEmailAsync(email);
        return user != null;
    }

    public async Task<(bool Success, UserProfileViewModel? Profile, IEnumerable<string>? Errors)> UpdateProfileAsync(string userId, UpdateProfileViewModel profile)
    {
        // The lock makes a survey or quiz that is submitted at the same time wait for the new track, or the other way round.
        await using var transaction = await _db.Database.BeginTransactionAsync();
        var user = await _db.LockUserAsync(userId);
        if (user == null)
            return (false, null, null);

        // Checked before anything changes, so a refused update leaves the profile as it was.
        var isEmployed = profile.IsEmployed ?? user.IsEmployed;
        var trackId = isEmployed ? user.TrackId : null;
        if (isEmployed && !string.IsNullOrWhiteSpace(profile.TrackName))
        {
            trackId = await _db.Tracks
                .Where(t => t.Name == profile.TrackName)
                .Select(t => (int?)t.Id)
                .FirstOrDefaultAsync();
            if (trackId == null)
                return (false, null, ["The selected track does not exist."]);
        }

        if (isEmployed && trackId == null)
            return (false, null, ["Please choose your track."]);

        user.FirstName = profile.FirstName ?? user.FirstName;
        user.LastName = profile.LastName ?? user.LastName;
        user.Gender = profile.Gender ?? user.Gender;
        user.BirthDate = profile.BirthDate ?? user.BirthDate;
        user.Collage = profile.Collage ?? user.Collage;
        user.YearsExperience = profile.YearsExperience ?? user.YearsExperience;

        // The survey is about the job in one track, and the quiz is for people without a job. After a change the old
        // answers would count as market data of the wrong track, so the user starts again.
        if (isEmployed != user.IsEmployed || (isEmployed && trackId != user.TrackId))
        {
            user.HasCompletedAssessment = false;
            await _db.SurveyResponses.Where(r => r.UserId == userId).ExecuteDeleteAsync();
            await _db.QuizResults.Where(r => r.UserId == userId).ExecuteDeleteAsync();
        }

        user.IsEmployed = isEmployed;
        user.TrackId = trackId;

        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
            return (false, null, result.Errors.Select(e => e.Description));

        await transaction.CommitAsync();
        return (true, await GetProfileAsync(userId), null);
    }

    public async Task<(bool Success, bool NotFound, bool Unauthorized, IEnumerable<string>? Errors)> DeleteAccountAsync(string? userId, string password)
    {
        if (userId == null)
            return (false, false, true, null);

        var user = await _userManager.FindByIdAsync(userId);
        if (user == null)
            return (false, true, false, null);

        if (!await CheckPasswordWithLockoutAsync(user, password))
            throw new RequestRejectedException(WrongPasswordMessage);

        var result = await _userManager.DeleteAsync(user);
        if (!result.Succeeded)
            return (false, false, false, result.Errors.Select(e => e.Description));

        return (true, false, false, null);
    }

    public async Task<UserProfileViewModel?> GetProfileAsync(string userId)
    {
        var user = await _userManager.Users
            .Include(u => u.Track)
            .FirstOrDefaultAsync(u => u.Id == userId);

        if (user == null)
        {
            return null;
        }

        return new UserProfileViewModel
        {
            Email = user.Email ?? string.Empty,
            FirstName = user.FirstName,
            LastName = user.LastName,
            Gender = user.Gender,
            BirthDate = user.BirthDate,
            Collage = user.Collage ?? string.Empty,
            IsEmployed = user.IsEmployed,
            YearsExperience = user.YearsExperience,
            TrackName = user.Track?.Name ?? "No Track Assigned"
        };
    }

    public async Task<(bool Success, string? Error)> RequestOtpAsync(string email)
    {
        if (IsOtpRequestLimited(email))
            return (false, "Too many requests. Please wait before requesting a new OTP.");

        var otp = GenerateRawOtp();
        var hashed = HashOtp(otp);
        _cache.Set(OtpKey(email), new OtpEntry(hashed),
            new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(OtpLifetimeMinutes),
                Priority = CacheItemPriority.High
            });

        try
        {
            await SendOtpEmailAsync(email, otp);
        }
        catch (EmailNotSentException)
        {
            // The user got nothing, so the attempt does not count.
            ReturnOtpRequest(email);
            throw;
        }

        return (true, null);
    }

    public string? VerifyOtp(string email, string otp)
    {
        if (!_cache.TryGetValue(OtpKey(email), out OtpEntry? entry))
            return null;

        var ip = _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString() ?? string.Empty;
        var matches = CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(HashOtp(otp)),
            Encoding.UTF8.GetBytes(entry!.Hash));

        lock (entry)
        {
            var failuresFromIp = entry.FailuresByIp.GetValueOrDefault(ip);
            if (failuresFromIp >= MaxFailedAttemptsPerIp || entry.Failures >= MaxFailedAttemptsPerCode)
                return null;

            if (!matches)
            {
                entry.FailuresByIp[ip] = failuresFromIp + 1;
                entry.Failures++;
                return null;
            }

            // A request that already holds this entry must not use the same code again.
            entry.Failures = MaxFailedAttemptsPerCode;
        }

        _cache.Remove(OtpKey(email));

        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        _cache.Set(VerifiedEmailPrefix + token, email, TimeSpan.FromMinutes(VerifiedEmailLifetimeMinutes));
        return token;
    }

    private static string OtpKey(string email) => OtpPrefix + email.ToUpperInvariant();

    /// <summary>A sent code and its wrong guesses. A new code is a new entry, so it starts from zero.</summary>
    private sealed class OtpEntry(string hash)
    {
        public string Hash { get; } = hash;
        public int Failures { get; set; }
        public Dictionary<string, int> FailuresByIp { get; } = new();
    }

    private bool IsOtpRequestLimited(string email)
    {
        var key = OtpRequestsPrefix + email.ToUpperInvariant();

        lock (OtpRequestsLock)
        {
            var requests = _cache.GetOrCreate(key, entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(OtpRequestWindowMinutes);
                return new StrongBox<int>();
            })!;

            if (requests.Value >= MaxOtpRequests)
                return true;

            requests.Value++;
            return false;
        }
    }

    private void ReturnOtpRequest(string email)
    {
        lock (OtpRequestsLock)
        {
            if (_cache.TryGetValue(OtpRequestsPrefix + email.ToUpperInvariant(), out StrongBox<int>? requests))
                requests!.Value--;
        }
    }

    private string GenerateRawOtp()
    {
        var bytes = new byte[4];
        RandomNumberGenerator.Fill(bytes);
        var number = BitConverter.ToUInt32(bytes, 0) % 1_000_000;
        return number.ToString("D6");
    }

    private string HashOtp(string otp)
    {
        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(otp));
        return Convert.ToHexString(hashBytes);
    }

    private async Task SendOtpEmailAsync(string toEmail, string otp)
    {
        var digits = string.Join("", otp.Select(d =>
            $"<td style='width:48px;height:56px;background:#EFF6FF;border:1.5px solid #DBEAFE;" +
            $"border-radius:10px;text-align:center;vertical-align:middle;" +
            $"font-family:monospace;font-size:24px;font-weight:700;color:#2563EB;" +
            $"padding:0;margin:0 4px;'>{d}</td>"
        ));
        var htmlBody = $"""
             <!DOCTYPE html>
             <html>
             <body style="margin:0;padding:0;background:#F9FAFB;
               font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',sans-serif;">
               <table width="100%" cellpadding="0" cellspacing="0" style="padding:32px 16px;">
                 <tr><td align="center">
                   <table width="520" cellpadding="0" cellspacing="0"
                     style="background:#FFFFFF;border-radius:12px;border:1px solid #E5E7EB;">

                     <!-- Top bar -->
                     <tr><td style="background:#2563EB;height:4px;border-radius:12px 12px 0 0;font-size:0;">&nbsp;</td></tr>

                     <!-- Body -->
                     <tr><td style="padding:36px 36px 28px;">

                       <!-- Logo -->
                       <table cellpadding="0" cellspacing="0" style="margin-bottom:28px;">
                         <tr>
                           <td style="padding-left:10px;font-size:18px;font-weight:700;
                             color:#2563EB;vertical-align:middle;letter-spacing:-0.3px;">
                             InsightHub
                           </td>
                         </tr>
                       </table>

                       <hr style="border:none;border-top:1px solid #E5E7EB;margin:0 0 24px;"/>

                       <p style="font-size:15px;color:#111827;margin:0 0 8px;">
                         Hello, <strong>{WebUtility.HtmlEncode(toEmail)}</strong>
                       </p>
                       <p style="font-size:14px;color:#6B7280;line-height:1.6;margin:0 0 28px;">
                         Use the code below to verify your email address.<br/>
                         This code is valid for <strong>5 minutes</strong> and can only be used once.
                       </p>

                       <!-- OTP label -->
                       <p style="font-size:11px;font-weight:600;color:#6B7280;
                         letter-spacing:1.5px;text-transform:uppercase;margin:0 0 12px;">
                         Verification code
                       </p>

                       <!-- OTP digits -->
                       <table cellpadding="0" cellspacing="4" style="margin-bottom:24px;">
                         <tr>{digits}</tr>
                       </table>

                       <!-- Expires -->
                       <table cellpadding="0" cellspacing="0" style="margin-bottom:28px;">
                         <tr>
                           <td style="width:6px;height:6px;background:#2563EB;
                             border-radius:50%;vertical-align:middle;"></td>
                           <td style="padding-left:6px;font-size:12px;
                             color:#2563EB;font-weight:500;">
                             Expires in 5 minutes
                           </td>
                         </tr>
                       </table>

                       <!-- Warning -->
                       <table width="100%" cellpadding="0" cellspacing="0"
                         style="background:#F9FAFB;border:1px solid #E5E7EB;border-radius:8px;">
                         <tr><td style="padding:12px 16px;font-size:12px;
                           color:#6B7280;line-height:1.7;">
                           If you didn't request this code, you can safely ignore this email.
                           Please do not share this code with anyone &mdash;
                           InsightHub will never ask for it.
                         </td></tr>
                       </table>

                     </td></tr>

                     <!-- Footer -->
                     <tr><td style="background:#F9FAFB;border-top:1px solid #E5E7EB;
                       border-radius:0 0 12px 12px;padding:16px 36px;
                       text-align:center;font-size:11px;color:#9CA3AF;line-height:1.8;">
                       This is an automated message from InsightHub &nbsp;&middot;&nbsp;
                       Please do not reply to this email
                     </td></tr>

                   </table>
                 </td></tr>
               </table>
             </body>
             </html>
             """;

        await _emailSender.SendAsync(toEmail, "Your InsightHub Verification Code", htmlBody);
    }


    private AuthResponseViewModel CreateAuthResponse(ApplicationUser user, string message)
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new(ClaimTypes.NameIdentifier, user.Id),
            new(ClaimTypes.Name, user.UserName ?? user.Email ?? string.Empty),
            new(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty),
            new("FirstName", user.FirstName),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(TokenStamp.ClaimType, TokenStamp.Hash(user.SecurityStamp ?? string.Empty))
        };

        var keyText = _configuration["Jwt:Key"];
        if (string.IsNullOrWhiteSpace(keyText))
        {
            throw new InvalidOperationException("Jwt:Key is missing");
        }

        var issuer = _configuration["Jwt:Issuer"] ?? string.Empty;
        var audience = _configuration["Jwt:Audience"] ?? string.Empty;
        var expires = DateTime.UtcNow.AddDays(7);

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(keyText));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: expires,
            signingCredentials: creds);

        return new AuthResponseViewModel
        {
            Token = new JwtSecurityTokenHandler().WriteToken(token),
            Expiration = expires,
            Username = user.UserName ?? user.Email ?? string.Empty,
            FirstName = user.FirstName,
            Message = message
        };
    }


}