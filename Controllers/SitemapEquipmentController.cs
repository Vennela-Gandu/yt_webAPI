using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using YouTubeCreator.Models;

public class SitemapEquipmentController : Controller
{
	private readonly EquipmentRepository _equipmentRepository;

	public SitemapEquipmentController(EquipmentRepository equipmentRepository)
	{
		_equipmentRepository = equipmentRepository;
	}

	[Route("sitemap-equipment.xml")]
	public async Task<IActionResult> GetSitemapEquipment()
	{
		string baseUrl = "https://www.ytcreator.in";
		List<EquipmentModel> equipments = (await _equipmentRepository.GetListAsync(1, int.MaxValue, null, null, true)).Equipments;
		StringBuilder sb = new StringBuilder();
		sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\r\n\t\t\t\t\t\t\t<urlset xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\">");
		foreach (EquipmentModel equipment in equipments)
		{
			// Drafts and scheduled items must not be indexed.
			if (!equipment.PublishedDate.HasValue || equipment.PublishedDate.Value > DateTime.UtcNow)
			{
				continue;
			}
			// Must match toSlug() in yt_webUI/src/app/utils/slug.util.ts — the detail route resolves by slug.
			string slug = equipment.Title.ToLower().Trim();
			slug = Regex.Replace(slug, "[^a-z0-9]+", "-");
			slug = Regex.Replace(slug, "^-+|-+$", "");
			string lastMod = equipment.PublishedDate.Value.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss+00:00");
			sb.Append($"\r\n\t\t\t\t\t\t  <url>\r\n\t\t\t\t\t\t\t<loc>{baseUrl}/equipment-detail/{slug}</loc>\r\n\t\t\t\t\t\t\t<lastmod>{lastMod}</lastmod>\r\n\t\t\t\t\t\t\t<changefreq>weekly</changefreq>\r\n\t\t\t\t\t\t\t<priority>0.7</priority>\r\n\t\t\t\t\t\t  </url>");
		}
		sb.Append("</urlset>");
		return Content(sb.ToString(), "application/xml", Encoding.UTF8);
	}
}
