using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using YouTubeCreator.Models;
using YouTubeCreator.Services;

/// <summary>
/// The FAQ category pages (/learninghub/faqs/&lt;category&gt;). The FAQ index
/// itself is in sitemap-pages.xml.
/// </summary>
public class SitemapFaqController : Controller
{
	private readonly PostRepository _postRepository;

	public SitemapFaqController(PostRepository postRepository)
	{
		_postRepository = postRepository;
	}

	[Route("sitemap-faqs.xml")]
	public async Task<IActionResult> GetSitemapFaqs()
	{
		string baseUrl = "https://www.ytcreator.in";

		// pageSize 0 returns every FAQ, each with the categories it is in.
		// Only categories holding a question are listed: an empty one is
		// noindex, and a sitemap must not list a page that asks not to be
		// indexed. FAQs carry no dates, so there is no lastmod to give.
		PagedFAQResponse all = await _postRepository.GetAllFAQs(1, 0, null, -1);
		HashSet<string> categories = new HashSet<string>();
		foreach (FAQModel faq in all.faqs ?? new List<FAQModel>())
		{
			foreach (CategoryDto category in faq.CategoryNames ?? new List<CategoryDto>())
			{
				categories.Add(SiteSlug.From(category.Name));
			}
		}

		StringBuilder sb = new StringBuilder();
		sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\r\n<urlset xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\">");
		foreach (string slug in categories)
		{
			sb.Append($"\r\n  <url>\r\n    <loc>{baseUrl}/learninghub/faqs/{slug}</loc>\r\n    <changefreq>weekly</changefreq>\r\n    <priority>0.6</priority>\r\n  </url>");
		}
		sb.Append("\r\n</urlset>");
		return Content(sb.ToString(), "application/xml", Encoding.UTF8);
	}
}
