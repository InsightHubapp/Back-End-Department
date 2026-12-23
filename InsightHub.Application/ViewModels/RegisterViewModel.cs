using InsightHub.Domain.Enums;
using System;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace InsightHub.Application.ViewModels;

public class RegisterViewModel
{
    [Required]
    [StringLength(50)]
    public string FirstName { get; set; } = string.Empty;

    [Required]
    [StringLength(50)]
    public string LastName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;

    /// <summary>The token returned by verify-otp for this email.</summary>
    [Required(ErrorMessage = "Email is not verified. Please request a new code.")]
    public string VerificationToken { get; set; } = string.Empty;

    [Required]
    [EnumDataType(typeof(Gender))]
    public Gender Gender { get; set; }

    [BirthDateRange]
    [JsonConverter(typeof(BirthDateJsonConverter))]
    public DateOnly? BirthDate { get; set; }

    [StringLength(50)]
    public string? Collage { get; set; }

    public bool IsEmployed { get; set; } = false;

    public int? TrackId { get; set; }

    [Range(0, 60)]
    public int? YearsExperience { get; set; }

    [Required]
    [DataType(DataType.Password)]
    [MinLength(6)]
    public string Password { get; set; } = string.Empty;

    [Required]
    [DataType(DataType.Password)]
    [Compare("Password", ErrorMessage = "Passwords do not match")]
    public string ConfirmPassword { get; set; } = string.Empty;
}
