namespace InsightHub.Application.ViewModels;

/// <summary>Sent before the user answers, so it must not contain the correct answer or the explanation.</summary>
public class InterviewQVM
{
    public int Id { get; set; }
    public string Question { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Difficulty { get; set; } = string.Empty;
    public List<InterviewQoptionVM> Answers { get; set; } = new();
}
