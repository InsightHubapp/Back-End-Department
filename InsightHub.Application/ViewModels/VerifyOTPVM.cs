using System.ComponentModel.DataAnnotations;
using System.Net.Mail;

namespace InsightHub.Application.ViewModels
{
    public class VerifyOTPVM
    {
        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required]
        [StringLength(6, MinimumLength = 6)]
        public string Otp { get; set; } = string.Empty;
    }
    public class SendOtpRequest : IValidatableObject
    {
        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        // [EmailAddress] also accepts "any text" <user@example.com>, which would put that text in our mail.
        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (!MailAddress.TryCreate(Email, out var address) || address.Address != Email)
                yield return new ValidationResult("The Email field is not a valid e-mail address.", new[] { nameof(Email) });
        }
    }
}