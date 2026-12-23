using InsightHub.Application.ViewModels;

namespace InsightHub.Application.Interfaces;

public interface IUserSubmissionService
{
    Task<UserSubmissionViewModel?> UserSubmissionAsync(string userId);

    /// <summary>Null for a user without a track.</summary>
    Task<string?> GetTrackNameAsync(string userId);
}
