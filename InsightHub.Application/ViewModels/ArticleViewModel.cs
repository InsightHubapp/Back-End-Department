namespace InsightHub.Application.ViewModels
{
    public class ArticleViewModel
    {
        public string Title { get; set; } = string.Empty;
        public string SourceName { get; set; } = string.Empty;
        public DateTime PublishedAt { get; set; }
        public string Url { get; set; } = string.Empty;
        public string UrlToImage { get; set; } = string.Empty;
    }
}

