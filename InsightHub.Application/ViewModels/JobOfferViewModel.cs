namespace InsightHub.Application.ViewModels
{
    public class JobOfferViewModel
    {
        public string Title { get; set; } = string.Empty;
        public string CompanyName { get; set; } = string.Empty;
        public string Location { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string RedirectUrl { get; set; } = string.Empty;
        public DateTime? CreatedDate { get; set; }
    }
}

