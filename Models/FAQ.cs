namespace YouTubeCreator.Models
{
    public class FAQ
    {
        public string Question { get; set; } = string.Empty;
        public string Answer { get; set; } = string.Empty;
    }
	public class FAQModel
	{
		public int FAQID { get; set; }
		public string Question { get; set; }
		public string Answer { get; set; }
		public string? CategoryIDs { get; set; }     // ? MULTIPLE
		public List<CategoryDto>? CategoryNames { get; set; }

		public int TotalCount { get; set; }
	}
	public class PagedFAQResponse
	{
		public int TotalCount { get; set; }
		public List<FAQModel> faqs { get; set; }
	}

}
