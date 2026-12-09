using System.Collections.Generic;

namespace YouTubeCreator.Models
{
	/// <summary>One retired path: 301 to ToUrl, or 410 with no target.</summary>
	public class UrlRedirectModel
	{
		public string FromPath { get; set; }
		public string ToUrl { get; set; }
		public int StatusCode { get; set; }
	}

	public class PostTitleModel
	{
		public int PostID { get; set; }
		public string Title { get; set; }
	}

	/// <summary>
	/// What the web server needs to answer an old or malformed URL: the
	/// retired paths, and each published post's title (its URL is built from
	/// the title) and the blog categories, so it can tell a category page from
	/// a broken link.
	/// </summary>
	public class RedirectTableModel
	{
		public IEnumerable<UrlRedirectModel> Redirects { get; set; }
		public IEnumerable<PostTitleModel> Posts { get; set; }
		public IEnumerable<string> BlogCategories { get; set; }
	}
}
