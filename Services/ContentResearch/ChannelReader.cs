using System.Net;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.Extensions.Caching.Memory;
using YouTubeCreator.Models;

namespace YouTubeCreator.Services.ContentResearch
{
	public interface IChannelReader
	{
		/// <summary>
		/// Reads a creator's own YouTube channel or Instagram page. Returns null
		/// when the page could not be read (blocked, private, not found).
		/// </summary>
		Task<ChannelSnapshot?> ReadAsync(string url, CancellationToken ct);
	}

	/// <summary>
	/// Reads the public parts of a creator's own channel or page so the research
	/// can be based on it:
	///   YouTube   — name, description, keywords and subscriber count from the
	///               channel page, and the latest uploads from the channel's
	///               public RSS feed (no API key needed).
	///   Instagram — name and follower/post counts from the profile page's
	///               preview tags. Posts themselves are not readable this way.
	/// Only youtube.com and instagram.com addresses are ever fetched, and the
	/// request identifies itself honestly as YTCreator.in's reader.
	/// </summary>
	public class ChannelReader : IChannelReader
	{
		private const string UserAgent = "Mozilla/5.0 (compatible; YTCreatorBot/1.0; +https://ytcreator.in)";
		private static readonly TimeSpan CacheFor = TimeSpan.FromHours(6);
		private const int MaxRecent = 8;

		// The channel's own ID; other channels' IDs (featured, related) appear on the page too.
		private static readonly Regex ExternalId = new(@"""externalId""\s*:\s*""(UC[\w-]{22})""", RegexOptions.Compiled);
		private static readonly Regex CanonicalId = new(@"<link\s+rel=""canonical""\s+href=""https://www\.youtube\.com/channel/(UC[\w-]{22})""", RegexOptions.Compiled);

		// The page header's own figures come first, e.g. "23.7M subscribers", "6.4K videos".
		private static readonly Regex HeaderSubscribers = new(@"""content""\s*:\s*""([\d.,]+\s*[KMB]?\s+subscribers?)""", RegexOptions.Compiled);
		private static readonly Regex HeaderVideos = new(@"""content""\s*:\s*""([\d.,]+\s*[KMB]?\s+videos?)""", RegexOptions.Compiled);

		private readonly IHttpClientFactory _http;
		private readonly IMemoryCache _cache;
		private readonly ILogger<ChannelReader> _log;

		public ChannelReader(IHttpClientFactory http, IMemoryCache cache, ILogger<ChannelReader> log)
		{
			_http = http;
			_cache = cache;
			_log = log;
		}

		public async Task<ChannelSnapshot?> ReadAsync(string url, CancellationToken ct)
		{
			if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)) return null;
			var isYouTube = SourceUrl.IsYouTube(url);
			var isInstagram = SourceUrl.IsInstagram(url);
			if (!isYouTube && !isInstagram) return null;

			// Always https, on the platform's own host.
			var target = new UriBuilder(uri) { Scheme = "https", Port = -1 }.Uri;

			var key = "channel-snapshot:" + (SourceUrl.Normalize(url) ?? target.ToString());
			if (_cache.TryGetValue(key, out ChannelSnapshot? cached)) return cached;

			ChannelSnapshot? snap = null;
			try
			{
				snap = isYouTube ? await ReadYouTubeAsync(target, ct) : await ReadInstagramAsync(target, ct);
			}
			catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Xml.XmlException)
			{
				if (ct.IsCancellationRequested) throw;
				_log.LogWarning("Channel reader: could not read {Host} page ({Error})", target.Host, ex.GetType().Name);
			}

			// Failures are cached briefly too, so a retry does not hammer the site.
			_cache.Set(key, snap, snap != null ? CacheFor : TimeSpan.FromMinutes(10));
			return snap;
		}

		/* ---------------- YouTube ---------------- */

		private async Task<ChannelSnapshot?> ReadYouTubeAsync(Uri url, CancellationToken ct)
		{
			var html = await GetAsync(url, ct, consentCookie: true);
			if (html == null) return null;

			var snap = new ChannelSnapshot
			{
				Platform = "youtube",
				Url = url.ToString(),
				Name = Meta(html, "og:title"),
				Description = Limit(Meta(html, "og:description", "description"), 600),
				Keywords = Limit(Meta(html, "keywords").Replace("\"", ""), 300),
				Audience = string.Join(" · ", new[] { HeaderSubscribers.Match(html), HeaderVideos.Match(html) }
					.Where(m => m.Success).Select(m => m.Groups[1].Value))
			};

			// Latest uploads from the channel's public feed.
			var id = ExternalId.Match(html);
			if (!id.Success) id = CanonicalId.Match(html);
			if (id.Success)
			{
				var feed = await GetAsync(new Uri("https://www.youtube.com/feeds/videos.xml?channel_id=" + id.Groups[1].Value), ct);
				if (feed != null) snap.Recent = ParseFeed(feed);
			}

			return string.IsNullOrEmpty(snap.Name) && snap.Recent.Count == 0 ? null : snap;
		}

		private static List<RecentUpload> ParseFeed(string xml)
		{
			XNamespace atom = "http://www.w3.org/2005/Atom";
			var doc = XDocument.Parse(xml);
			return doc.Root?.Elements(atom + "entry")
				.Select(e => new RecentUpload
				{
					Title = Limit((string?)e.Element(atom + "title") ?? "", 160),
					Url = (string?)e.Elements(atom + "link").FirstOrDefault()?.Attribute("href") ?? "",
					Published = ((string?)e.Element(atom + "published") ?? "").Split('T')[0]
				})
				.Where(r => r.Title.Length > 0)
				.Take(MaxRecent)
				.ToList() ?? new();
		}

		/* ---------------- Instagram ---------------- */

		private async Task<ChannelSnapshot?> ReadInstagramAsync(Uri url, CancellationToken ct)
		{
			var html = await GetAsync(url, ct);
			if (html == null) return null;

			// e.g. "YT Creator (@yt.creator.in) • Instagram photos and videos"
			var title = Meta(html, "og:title");
			// e.g. "5 Followers, 11 Following, 234 Posts - See Instagram photos and videos from YT Creator (@yt.creator.in)"
			var desc = Meta(html, "og:description");
			if (string.IsNullOrEmpty(title) && string.IsNullOrEmpty(desc)) return null;

			var name = Regex.Replace(title, @"\s*•\s*Instagram.*$", "").Trim();
			var counts = desc.Split(" - ", 2)[0].Trim();

			return new ChannelSnapshot
			{
				Platform = "instagram",
				Url = url.ToString(),
				Name = Limit(name, 120),
				Audience = Regex.IsMatch(counts, @"\d") ? Limit(counts, 120) : ""
			};
		}

		/* ---------------- helpers ---------------- */

		private async Task<string?> GetAsync(Uri url, CancellationToken ct, bool consentCookie = false)
		{
			var client = _http.CreateClient();
			client.Timeout = TimeSpan.FromSeconds(12);

			using var req = new HttpRequestMessage(HttpMethod.Get, url);
			req.Headers.TryAddWithoutValidation("User-Agent", UserAgent);
			req.Headers.TryAddWithoutValidation("Accept-Language", "en-US,en;q=0.8");
			// Skips YouTube's cookie-consent interstitial in regions that show one.
			if (consentCookie) req.Headers.TryAddWithoutValidation("Cookie", "SOCS=CAI");

			using var res = await client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
			if (!res.IsSuccessStatusCode) return null;

			// Redirects must stay on the platform (e.g. not to a login domain).
			var final = res.RequestMessage?.RequestUri;
			if (final != null && !SourceUrl.IsYouTube(final.ToString()) && !SourceUrl.IsInstagram(final.ToString())) return null;

			// Channel pages are large; everything needed is in the first few MB.
			await using var stream = await res.Content.ReadAsStreamAsync(ct);
			using var reader = new StreamReader(stream);
			var buffer = new char[4 * 1024 * 1024];
			var read = await reader.ReadBlockAsync(buffer.AsMemory(), ct);
			return new string(buffer, 0, read);
		}

		/// <summary>Content of the first meta tag with any of the given property/name values.</summary>
		private static string Meta(string html, params string[] names)
		{
			foreach (var name in names)
			{
				var n = Regex.Escape(name);
				var m = Regex.Match(html, $@"<meta\s+(?:property|name|itemprop)=""{n}""\s+content=""([^""]*)""", RegexOptions.IgnoreCase);
				if (!m.Success)
					m = Regex.Match(html, $@"<meta\s+content=""([^""]*)""\s+(?:property|name|itemprop)=""{n}""", RegexOptions.IgnoreCase);
				if (m.Success && m.Groups[1].Value.Trim().Length > 0)
					return WebUtility.HtmlDecode(m.Groups[1].Value).Trim();
			}
			return "";
		}

		private static string Limit(string s, int max) =>
			s.Length > max ? s[..(max - 1)].TrimEnd() + "…" : s;
	}
}
