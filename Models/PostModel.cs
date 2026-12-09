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
		public DateTime? UpdatedDate { get; set; }   // set when an already-published post is edited
		public string? AuthorName { get; set; }
		// URL of the picture shown between the title and the body, and used as
		// the preview image when the article is shared. Null when none was set.
		public string? FeaturedImage { get; set; }
		public int Views { get; set; }           // ✅ how many times the post has been opened
		public int TotalCount { get; set; }
	}
	/// <summary>One row of the admin blog table (sp_Post_AdminList).</summary>
	public class PostAdminDto
	{
		public int PostID { get; set; }
		public string Title { get; set; }
		public string? ShortDescription { get; set; }
		public string? Keywords { get; set; }
		public string? AuthorName { get; set; }
		public DateTime? PublishedDate { get; set; }
		public DateTime? UpdatedDate { get; set; }
		public int Views { get; set; }
		public string? Status { get; set; }      // Draft / Scheduled / Published
		public string? Categories { get; set; }  // comma separated names
	}

	public class CategoryDto
	{
		public string Name { get; set; }
	}
	public class CategoryModel
	{
		public int CategoryID { get; set; }
		public string Name { get; set; }
		/// <summary>Published posts in the category (see Data/Sql/CategoryPostCount.sql).</summary>
		public int PostCount { get; set; }
	}
	public class PagedPostResponse
	{
		public int TotalCount { get; set; }
		public List<PostModel> Posts { get; set; }
	}


}
