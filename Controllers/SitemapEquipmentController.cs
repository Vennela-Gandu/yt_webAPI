using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using YouTubeCreator.Models;
using YouTubeCreator.Services;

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
			// The detail route resolves the guide by this slug.
			string slug = SiteSlug.From(equipment.Title);
			string lastMod = equipment.PublishedDate.Value.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss+00:00");
			sb.Append($"\r\n\t\t\t\t\t\t  <url>\r\n\t\t\t\t\t\t\t<loc>{baseUrl}/equipment-detail/{slug}</loc>\r\n\t\t\t\t\t\t\t<lastmod>{lastMod}</lastmod>\r\n\t\t\t\t\t\t\t<changefreq>weekly</changefreq>\r\n\t\t\t\t\t\t\t<priority>0.7</priority>\r\n\t\t\t\t\t\t  </url>");
		}

		// Category pages (/equipment/<category>, main or sub), dated by their
		// newest guide. Only categories with a published guide — an empty one
		// has nothing to index. A name several categories share (each main
		// category's "Others") is left out: its URL can only ever open the
		// first of them, so it does not reliably name one page.
		Dictionary<string, int> slugUses = new Dictionary<string, int>();
		foreach (EquipmentCategoryDto category in await _equipmentRepository.GetCategoriesAsync())
		{
			string slug = SiteSlug.From(category.Name);
			slugUses[slug] = slugUses.GetValueOrDefault(slug) + 1;
		}

		Dictionary<string, DateTime> categories = new Dictionary<string, DateTime>();
		foreach (EquipmentModel equipment in equipments)
		{
			if (!equipment.PublishedDate.HasValue || equipment.PublishedDate.Value > DateTime.UtcNow)
			{
				continue;
			}
			foreach (EquipmentCategoryDto category in equipment.Categories ?? new List<EquipmentCategoryDto>())
			{
				string slug = SiteSlug.From(category.Name);
				if (slugUses.GetValueOrDefault(slug) != 1)
				{
					continue;
				}
				if (!categories.TryGetValue(slug, out DateTime newest) || equipment.PublishedDate.Value > newest)
				{
					categories[slug] = equipment.PublishedDate.Value;
				}
			}
		}
		foreach (KeyValuePair<string, DateTime> category in categories)
		{
			string lastMod = category.Value.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss+00:00");
			sb.Append($"\r\n\t\t\t\t\t\t  <url>\r\n\t\t\t\t\t\t\t<loc>{baseUrl}/equipment/{category.Key}</loc>\r\n\t\t\t\t\t\t\t<lastmod>{lastMod}</lastmod>\r\n\t\t\t\t\t\t\t<changefreq>weekly</changefreq>\r\n\t\t\t\t\t\t\t<priority>0.6</priority>\r\n\t\t\t\t\t\t  </url>");
		}

		sb.Append("</urlset>");
		return Content(sb.ToString(), "application/xml", Encoding.UTF8);
	}
}
