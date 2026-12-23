using InsightHub.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace InsightHub.Application.ViewModels;

/// <summary>A field that is missing or null stays unchanged.</summary>
public class UpdateProfileViewModel
{
    private const string NotBlank = @"[\s\S]*\S[\s\S]*";

    [StringLength(50, MinimumLength = 1)]
    [RegularExpression(NotBlank, ErrorMessage = "The first name cannot be blank.")]
    public string? FirstName { get; set; }

    [StringLength(50, MinimumLength = 1)]
    [RegularExpression(NotBlank, ErrorMessage = "The last name cannot be blank.")]
    public string? LastName { get; set; }

    [EnumDataType(typeof(Gender))]
    public Gender? Gender { get; set; }

    [BirthDateRange]
    [JsonConverter(typeof(BirthDateJsonConverter))]
    public DateOnly? BirthDate { get; set; }

    [StringLength(50)]
    public string? Collage { get; set; }

    public bool? IsEmployed { get; set; }

    [Range(0, 60)]
    public int? YearsExperience { get; set; }

    /// <summary>Only used for employed users.</summary>
    public string? TrackName { get; set; }
}
