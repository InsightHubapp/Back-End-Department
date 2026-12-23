namespace InsightHub.Infrastructure.Services;

public static class Paging
{
    private const int MaxPage = 1_000_000;
    private const int MaxPageSize = 50;

    /// <summary>Brings values from the query string into a range that is safe to query.</summary>
    public static (int Page, int PageSize) Clamp(int page, int pageSize) =>
        (Math.Clamp(page, 1, MaxPage), Math.Clamp(pageSize, 1, MaxPageSize));
}
