using System.Text.RegularExpressions;

namespace YouTubeCreator.Services.ContentResearch
{
	/// <summary>
	/// The safety filter for the Content Ideas tools. It runs on the user's
	/// input before any research, and on every suggestion and source link the
	/// research returns. The prompt asks the model for the same rules; this is
	/// the check that does not depend on the model following them.
	/// </summary>
	public static class ContentSafety
	{
		// Betting and gambling, adult content, and illegal or fraudulent
		// activity. Whole words, so "alphabet" or "sexton" do not match.
		private static readonly Regex Prohibited = new(
			@"\b(" +
			@"bet(s|ting)?\s*(app|apps|site|sites|tips?|id|prediction|predictions)|betting|bookie|bookmaker|casino|gambl(e|ing)|satta|matka|teen\s*patti\s*(real|cash|money)|rummy\s*(cash|real\s*money)|" +
			@"porn\w*|xxx|nsfw|onlyfans|nude|nudity|sex(y|ual|ually)?\s*(video|content|chat)|erotic\w*|escort(s|ing)?|adult\s*(content|video|site|entertainment)|" +
			@"buy\s*(drugs|weed|cocaine|guns?|followers|subscribers|views)|drug\s*dealing|" +
			@"hack(ing)?\s*(someone|accounts?|instagram|facebook|whatsapp)|phishing|carding|money\s*doubl\w*|ponzi|pyramid\s*scheme|fake\s*(id|documents|reviews)|pirat(ed|ing)\s*(movies?|software)|" +
			@"loan\s*app\s*scam|get\s*rich\s*quick" +
			@")\b",
			RegexOptions.IgnoreCase | RegexOptions.Compiled);

		// Sources on domains that are clearly about the same topics.
		private static readonly Regex ProhibitedDomain = new(
			@"(bet|casino|gambl|porn|xxx|onlyfans|satta|matka)",
			RegexOptions.IgnoreCase | RegexOptions.Compiled);

		/// <summary>True when the text asks for or contains prohibited content.</summary>
		public static bool IsProhibited(string? text)
			=> !string.IsNullOrWhiteSpace(text) && Prohibited.IsMatch(text);

		public static bool IsProhibitedSource(string url)
		{
			if (!Uri.TryCreate(url, UriKind.Absolute, out var u)) return true;
			return ProhibitedDomain.IsMatch(u.Host);
		}

		public const string Rules =
			"Never suggest, promote or link to: betting or gambling apps and services, adult or sexually explicit material, " +
			"vulgar or obscene language, illegal products, services or activities, fraud, scams or deceptive schemes, " +
			"dangerous or unlawful activities presented as instructions, or content that infringes intellectual property or privacy. " +
			"Apply the laws and platform rules of the selected country; do not rename prohibited content to get around them. " +
			"Exclude any researched source that contains prohibited material. If the legal status of a topic is uncertain, leave it out. " +
			"All titles, hooks and text must be clean, professional and suitable for a general audience.";
	}
}
