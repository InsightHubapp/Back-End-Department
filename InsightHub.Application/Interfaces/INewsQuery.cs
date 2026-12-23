using InsightHub.Application.ViewModels;

namespace InsightHub.Application.Interfaces;

public interface INewsQuery
{
    Task<PagedResult<ArticleViewModel>> GetArticlesAsync(IReadOnlyCollection<string> categories, int page, int pageSize, CancellationToken cancellationToken);
}
