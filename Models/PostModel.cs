namespace YouTubeCreator.Models
{
	public class PostJsonWrapper
	{
		public List<PostModel> Posts { get; set; }
	}
	public class PostModel
	{
		public int PostID { get; set; }
		public string Title { get; set; }
		public string Description { get; set; }
		public string? Keywords { get; set; }
		public string? CategoryIDs { get; set; }     // ✅ MULTIPLE
		public List<CategoryDto>? CategoryNames { get; set; }
		public string ShortDescription { get; set; }   // ✅ NEW


		public DateTime? PublishedDate { get; set; }
		public int Views { get; set; }           // ✅ how many times the post has been opened
		public int TotalCount { get; set; }
	}
	public class CategoryDto
	{
		public string Name { get; set; }
	}
	public class CategoryModel
	{
		public int CategoryID { get; set; }
		public string Name { get; set; }
	}
	public class PagedPostResponse
	{
		public int TotalCount { get; set; }
		public List<PostModel> Posts { get; set; }
	}


}
