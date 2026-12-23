using System.ComponentModel.DataAnnotations;

namespace InsightHub.Domain.Entities;

public class QuizResult
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }

    /// <summary>How clearly the answers point to the first track. Empty for results of the quiz before that was known.</summary>
    [MaxLength(20)]
    public string Clarity { get; set; } = string.Empty;

    public ICollection<QuizResultTrack> Tracks { get; set; } = new List<QuizResultTrack>();
}
