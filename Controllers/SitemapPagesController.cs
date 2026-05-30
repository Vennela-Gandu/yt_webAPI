// YouTubeCreator, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null
// YouTubeCreator.Controllers.SitemapPagesController
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;

public class SitemapPagesController : Controller
{
	private readonly UserRepository _repo;

	public SitemapPagesController(UserRepository repo)
	{
		_repo = repo;
	}

	[Route("sitemap-pages.xml")]
	public async Task<IActionResult> GetSitemapPage()
	{
		string baseUrl = "https://www.ytcreator.in";
		string today = DateTime.UtcNow.ToString("yyyy-MM-dd");
		List<string> pages = await _repo.GetToolUrlsAsync("static");
		StringBuilder sb = new StringBuilder();
		sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\r\n\t\t\t\t\t\t<urlset xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\">");
		foreach (string page in pages)
		{
			StringBuilder stringBuilder = sb;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(133, 3, stringBuilder);
			handler.AppendLiteral("\r\n\t\t\t  <url>\r\n\t\t\t\t<loc>");
			handler.AppendFormatted(baseUrl);
			handler.AppendFormatted(page);
			handler.AppendLiteral("</loc>\r\n\t\t\t\t<lastmod>");
			handler.AppendFormatted(today);
			handler.AppendLiteral("</lastmod>\r\n\t\t\t\t<changefreq>daily</changefreq>\r\n\t\t\t\t<priority>0.8</priority>\r\n\t\t\t  </url>");
			stringBuilder.Append(ref handler);
		}
		sb.Append("</urlset>");
		return Content(sb.ToString(), "application/xml", Encoding.UTF8);
	}
}
