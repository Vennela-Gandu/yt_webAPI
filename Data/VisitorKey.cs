// YouTubeCreator, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null
// YouTubeCreator.Data.VisitorKey
using System;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;

/// <summary>
/// Identifies a voter without requiring an account.
///
/// Likes have to be one-per-person to mean anything, but the site has no
/// sign-in for visitors. This derives a stable key from what the request
/// already carries — the caller's address and user agent — and stores only the
/// hash, so no address is written to the database.
///
/// It is deliberately modest: someone determined to vote twice can change
/// network or browser. It stops the ordinary case, which is a page refresh or
/// a second click counting again.
/// </summary>
public static class VisitorKey
{
	public static string For(HttpRequest request)
	{
		if (request == null)
		{
			return "unknown";
		}

		// Behind IIS or Cloudflare the real caller is in a forwarded header;
		// RemoteIpAddress would otherwise be the proxy, giving every visitor
		// the same key.
		string address =
			First(request.Headers["CF-Connecting-IP"])
			?? First(request.Headers["X-Forwarded-For"])
			?? request.HttpContext?.Connection?.RemoteIpAddress?.ToString()
			?? "unknown";

		string agent = request.Headers["User-Agent"].ToString() ?? string.Empty;

		using SHA256 sha = SHA256.Create();
		byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(address + "|" + agent));

		return Convert.ToHexString(hash).ToLowerInvariant();
	}

	/// <summary>
	/// The first address in a forwarded header: it is a comma-separated chain,
	/// and the original caller is at the front.
	/// </summary>
	private static string First(string value)
	{
		if (string.IsNullOrWhiteSpace(value))
		{
			return null;
		}

		string first = value.Split(',')[0].Trim();
		return string.IsNullOrEmpty(first) ? null : first;
	}
}
