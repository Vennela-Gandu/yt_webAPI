// YouTubeCreator, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null
// YouTubeCreator.Controllers.SitemapBlogController
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using YouTubeCreator.Models;
using YouTubeCreator.Services;

public class SitemapBlogController : Controller
{
	private readonly UserRepository _repo;

	private readonly PostRepository _postRepository;

	public SitemapBlogController(UserRepository repo, PostRepository postRepository)
	{
		_repo = repo;
		_postRepository = postRepository;
	}

	[Route("sitemap-blog.xml")]
	public async Task<IActionResult> GetSitemapBlog()
	{
		string baseUrl = "https://www.ytcreator.in";
		List<PostModel> blogs = (await _postRepository.GetByCategoryAsync(1, 0, null, -1)).Posts;
		DateTime.UtcNow.ToString("yyyy-MM-dd");
		StringBuilder sb = new StringBuilder();
		sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\r\n\t\t\t\t\t\t\t<urlset xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\">");
		foreach (PostModel blog in blogs)
		{
			string slug = SiteSlug.From(blog.Title);
			string lastMod = ((!blog.PublishedDate.HasValue) ? DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss+00:00") : blog.PublishedDate.Value.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss+00:00"));
			StringBuilder stringBuilder = sb;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(159, 4, stringBuilder);
			handler.AppendLiteral("\r\n\t\t\t\t\t\t  <url>\r\n\t\t\t\t\t\t\t<loc>");
			handler.AppendFormatted(baseUrl);
			handler.AppendLiteral("/blog/");
			handler.AppendFormatted(slug);
			handler.AppendLiteral("/");
			handler.AppendFormatted(blog.PostID);
			handler.AppendLiteral("</loc>\r\n\t\t\t\t\t\t\t<lastmod>");
			handler.AppendFormatted(lastMod);
			handler.AppendLiteral("</lastmod>\r\n\t\t\t\t\t\t\t<changefreq>weekly</changefreq>\r\n\t\t\t\t\t\t\t<priority>0.9</priority>\r\n\t\t\t\t\t\t  </url>");
			stringBuilder.Append(ref handler);
		}

		// Category pages (/blog/<category>), dated by their newest post. Only
		// categories with a published post: an empty one is noindex, and a
		// sitemap must not list a page that asks not to be indexed.
		Dictionary<string, DateTime?> categories = new Dictionary<string, DateTime?>();
		foreach (PostModel blog in blogs)
		{
			foreach (CategoryDto category in blog.CategoryNames ?? new List<CategoryDto>())
			{
				string slug = SiteSlug.From(category.Name);
				if (!categories.TryGetValue(slug, out DateTime? newest)
					|| newest == null || blog.PublishedDate > newest)
				{
					categories[slug] = blog.PublishedDate;
				}
			}
		}
		foreach (KeyValuePair<string, DateTime?> category in categories)
		{
			string lastMod = (category.Value ?? DateTime.UtcNow).ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss+00:00");
			sb.Append($"\r\n\t\t\t\t\t\t  <url>\r\n\t\t\t\t\t\t\t<loc>{baseUrl}/blog/{category.Key}</loc>\r\n\t\t\t\t\t\t\t<lastmod>{lastMod}</lastmod>\r\n\t\t\t\t\t\t\t<changefreq>weekly</changefreq>\r\n\t\t\t\t\t\t\t<priority>0.6</priority>\r\n\t\t\t\t\t\t  </url>");
		}

		sb.Append("</urlset>");
		return Content(sb.ToString(), "application/xml", Encoding.UTF8);
	}
}
