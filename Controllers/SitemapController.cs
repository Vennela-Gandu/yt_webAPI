// YouTubeCreator, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null
// YouTubeCreator.Controllers.SitemapController
using System;
using System.Text;
using Microsoft.AspNetCore.Mvc;

public class SitemapController : Controller
{
	private readonly UserRepository _repo;

	public SitemapController(UserRepository repo)
	{
		_repo = repo;
	}

	public IActionResult Index()
	{
		return View();
	}

	[HttpGet("sitemap.xml")]
	public IActionResult GetSitemap()
	{
		string baseUrl = "https://www.ytcreator.in";
		string today = DateTime.UtcNow.ToString("yyyy-MM-dd");
		string xml = $"<?xml version=\"1.0\" encoding=\"UTF-8\"?>\r\n\t\t  <sitemapindex xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\">\r\n\t\t  <sitemap>\r\n\t\t\t<loc>{baseUrl}/sitemap-pages.xml</loc>\r\n\t\t\t<lastmod>{today}</lastmod>\r\n\t\t  </sitemap>\r\n\t\t  <sitemap>\r\n\t\t\t<loc>{baseUrl}/sitemap-blog.xml</loc>\r\n\t\t\t<lastmod>{today}</lastmod>\r\n\t\t  </sitemap>\r\n\t\t  <sitemap>\r\n\t\t\t<loc>{baseUrl}/sitemap-tools.xml</loc>\r\n\t\t\t<lastmod>{today}</lastmod>\r\n\t\t  </sitemap>\r\n\t\t  <sitemap>\r\n\t\t\t<loc>{baseUrl}/sitemap-equipment.xml</loc>\r\n\t\t\t<lastmod>{today}</lastmod>\r\n\t\t  </sitemap>\r\n\t\t  <sitemap>\r\n\t\t\t<loc>{baseUrl}/sitemap-faqs.xml</loc>\r\n\t\t\t<lastmod>{today}</lastmod>\r\n\t\t  </sitemap>\r\n\t\t</sitemapindex>";
		return Content(xml, "application/xml", Encoding.UTF8);
	}
}
