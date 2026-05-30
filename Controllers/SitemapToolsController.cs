// YouTubeCreator, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null
// YouTubeCreator.Controllers.SitemapToolsController
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;

public class SitemapToolsController : Controller
{
	private readonly UserRepository _repo;

	public SitemapToolsController(UserRepository repo)
	{
		_repo = repo;
	}

	[Route("sitemap-tools.xml")]
	public async Task<IActionResult> GetSitemapTool()
	{
		string baseUrl = "https://www.ytcreator.in";
		List<string> tools = await _repo.GetToolUrlsAsync("tool");
		string today = DateTime.UtcNow.ToString("yyyy-MM-dd");
		StringBuilder sb = new StringBuilder();
		sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\r\n\t\t\t\t\t\t\t<urlset xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\">");
		foreach (string tool in tools)
		{
			StringBuilder stringBuilder = sb;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(141, 3, stringBuilder);
			handler.AppendLiteral("\r\n\t\t\t\t  <url>\r\n\t\t\t\t\t<loc>");
			handler.AppendFormatted(baseUrl);
			handler.AppendFormatted(tool);
			handler.AppendLiteral("</loc>\r\n\t\t\t\t\t<lastmod>");
			handler.AppendFormatted(today);
			handler.AppendLiteral("</lastmod>\r\n\t\t\t\t\t<changefreq>monthly</changefreq>\r\n\t\t\t\t\t<priority>0.7</priority>\r\n\t\t\t\t  </url>");
			stringBuilder.Append(ref handler);
		}
		sb.Append("</urlset>");
		return Content(sb.ToString(), "application/xml", Encoding.UTF8);
	}
}
