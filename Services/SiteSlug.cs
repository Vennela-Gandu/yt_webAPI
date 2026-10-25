using System.Text.RegularExpressions;

namespace YouTubeCreator.Services
{
	/// <summary>
	/// The URL segment the website builds from a title or a category name.
	/// Must match toSlug() in yt_webUI/src/app/utils/slug.util.ts: the pages
	/// find their record by comparing slugs, so a sitemap URL built any other
	/// way would point at a page that cannot find what it is about.
	/// </summary>
	public static class SiteSlug
	{
		public static string From(string text)
		{
			string slug = (text ?? string.Empty).ToLower().Trim();
			slug = Regex.Replace(slug, "[^a-z0-9]+", "-");
			return Regex.Replace(slug, "^-+|-+$", "");
		}
	}
}
