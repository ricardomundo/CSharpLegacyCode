using System.ComponentModel.DataAnnotations;

namespace CodeRAG.Web.Models.ViewModels
{
    public class FaqCreateViewModel
    {
        [Required, MinLength(10, ErrorMessage = "Question must be at least 10 characters.")]
        [Display(Name = "Question")]
        public string Question { get; set; } = "";

        [Required, MinLength(10, ErrorMessage = "Answer must be at least 10 characters.")]
        [Display(Name = "Answer")]
        public string Answer { get; set; } = "";

        [Display(Name = "Category")]
        public string Category { get; set; } = "General";

        [Display(Name = "Publish immediately")]
        public bool IsPublished { get; set; } = false;
    }

    public class FaqEditViewModel : FaqCreateViewModel
    {
        public Guid Id { get; set; }
    }
}
