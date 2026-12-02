using System.Web;

namespace YouTubeCreator.Services.ContentResearch
{
	/// <summary>
	/// URL helpers for the research tools: validating what users submit and
	/// normalising links so a suggestion's URL can be matched against the pages
	/// the web search actually returned.
	/// </summary>
	public static class SourceUrl
	{
		private static readonly string[] YouTubeHosts = { "youtube.com", "youtu.be" };
		private static readonly string[] InstagramHosts = { "instagram.com" };

		public static bool IsYouTube(string? url) => HostIn(url, YouTubeHosts);
		public static bool IsInstagram(string? url) => HostIn(url, InstagramHosts);

		/// <summary>
		/// A comparable form: host without www./m., lower-case path without a
		/// trailing slash, and only the query parameters that identify content
		/// (v, list). Tracking parameters such as utm_source are dropped.
		/// Null when the text is not an absolute http(s) URL.
		/// </summary>
		public static string? Normalize(string? url)
		{
			if (string.IsNullOrWhiteSpace(url)) return null;
			if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var u)) return null;
			if (u.Scheme != Uri.UriSchemeHttp && u.Scheme != Uri.UriSchemeHttps) return null;

			var host = StripPrefixes(u.Host.ToLowerInvariant());
			var query = HttpUtility.ParseQueryString(u.Query);

			if (host == "youtu.be")
			{
				var id = u.AbsolutePath.Trim('/');
				return id.Length == 0 ? null : $"youtube.com/watch?v={id}";
			}

			var path = Uri.UnescapeDataString(u.AbsolutePath).TrimEnd('/').ToLowerInvariant();

			// YouTube Shorts and watch pages are the same video.
			if (host == "youtube.com" && path.StartsWith("/shorts/"))
				return $"youtube.com/watch?v={path["/shorts/".Length..]}";

			var keep = new List<string>();
			foreach (var k in new[] { "v", "list" })
			{
				var v = query[k];
				if (!string.IsNullOrEmpty(v)) keep.Add($"{k}={v}");
			}

			return host + path + (keep.Count > 0 ? "?" + string.Join("&", keep) : "");
		}

		/// <summary>
		/// The channel or page identity in a URL — "@handle", "channel/UC…", or an
		/// Instagram username — so a submitted page counts as reviewed when the
		/// research reached any page of it.
		/// </summary>
		public static string? Identity(string? url)
		{
			var n = Normalize(url);
			if (n == null) return null;
			var slash = n.IndexOf('/');
			if (slash < 0) return null;
			var host = n[..slash];
			var parts = n[(slash + 1)..].Split('?')[0].Split('/', StringSplitOptions.RemoveEmptyEntries);
			if (parts.Length == 0) return null;

			if (host == "youtube.com")
			{
				if (parts[0].StartsWith('@')) return host + "/" + parts[0];
				if (parts.Length > 1 && (parts[0] == "channel" || parts[0] == "c" || parts[0] == "user"))
					return host + "/" + parts[0] + "/" + parts[1];
				return null;
			}

			if (host == "instagram.com")
			{
				var reserved = new[] { "p", "reel", "reels", "explore", "stories", "tv" };
				return reserved.Contains(parts[0]) ? null : host + "/" + parts[0];
			}

			return null;
		}

		/// <summary>A short readable label for a link: host and path.</summary>
		public static string Label(string url)
		{
			if (!Uri.TryCreate(url, UriKind.Absolute, out var u)) return url;
			var host = StripPrefixes(u.Host.ToLowerInvariant());
			var path = Uri.UnescapeDataString(u.AbsolutePath).TrimEnd('/');
			var label = host + path;
			// Keep what identifies a video or playlist; "youtube.com/watch" alone says nothing.
			var query = HttpUtility.ParseQueryString(u.Query);
			if (!string.IsNullOrEmpty(query["v"])) label += "?v=" + query["v"];
			else if (!string.IsNullOrEmpty(query["list"])) label += "?list=" + query["list"];
			return label.Length > 80 ? label[..77] + "…" : label;
		}

		/// <summary>The URL without tracking parameters, for display.</summary>
		public static string Clean(string url)
		{
			if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var u)) return url.Trim();
			var query = HttpUtility.ParseQueryString(u.Query);
			foreach (var k in query.AllKeys.Where(k => k != null && k.StartsWith("utm_", StringComparison.OrdinalIgnoreCase)).ToList())
				query.Remove(k);
			var b = new UriBuilder(u) { Query = query.ToString() ?? "" };
			if (b.Uri.IsDefaultPort) b.Port = -1;
			return b.Uri.ToString();
		}

		private static bool HostIn(string? url, string[] hosts)
		{
			if (string.IsNullOrWhiteSpace(url)) return false;
			if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var u)) return false;
			if (u.Scheme != Uri.UriSchemeHttp && u.Scheme != Uri.UriSchemeHttps) return false;
			var host = StripPrefixes(u.Host.ToLowerInvariant());
			return hosts.Contains(host);
		}

		private static string StripPrefixes(string host)
		{
			foreach (var p in new[] { "www.", "m.", "in." })
				if (host.StartsWith(p)) return host[p.Length..];
			return host;
		}
	}
}
