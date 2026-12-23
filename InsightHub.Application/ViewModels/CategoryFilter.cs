using System.ComponentModel.DataAnnotations;

namespace InsightHub.Application.ViewModels
{
    public class CategoryFilter
    {
        [Required]
        public string CategoryName { get; set; } = string.Empty;
    }
}

