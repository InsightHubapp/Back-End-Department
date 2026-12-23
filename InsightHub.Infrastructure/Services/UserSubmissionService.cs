using InsightHub.Application.Interfaces;
using InsightHub.Application.ViewModels;
using InsightHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InsightHub.Infrastructure.Services;

public class UserSubmissionService(AppDbContext db) : IUserSubmissionService
{
    public Task<UserSubmissionViewModel?> UserSubmissionAsync(string userId) =>
        db.Users
            .Where(u => u.Id == userId)
            .Select(u => new UserSubmissionViewModel
            {
                IsEmployed = u.IsEmployed,
                HasCompletedAssessment = u.HasCompletedAssessment
            })
            .FirstOrDefaultAsync();

    public Task<string?> GetTrackNameAsync(string userId) =>
        db.Users
            .Where(u => u.Id == userId)
            .Select(u => u.Track!.Name)
            .FirstOrDefaultAsync();
}
