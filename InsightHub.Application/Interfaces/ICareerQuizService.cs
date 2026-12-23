using InsightHub.Application.ViewModels;

namespace InsightHub.Application.Interfaces;

public interface ICareerQuizService
{
    List<CareerQuizQuestionViewModel> GetQuestions();
    Task<CareerQuizStoredResultViewModel> GetMatchResultAsync(string userId, SubmitFullMatchViewModel model);
    Task<CareerQuizStoredResultViewModel?> GetStoredResultAsync(string userId);
}
