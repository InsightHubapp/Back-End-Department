using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace InsightHub.Application.ViewModels
{
    public class FullMatchAnswerInput
    {
        [JsonRequired]
        public int QuestionId { get; set; }

        [JsonRequired]
        public int AnswerValue { get; set; }
    }

    public class SubmitFullMatchViewModel
    {
        [Required]
        public List<FullMatchAnswerInput> Answers { get; set; } = new();
    }
}
