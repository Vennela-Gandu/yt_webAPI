using System.Text.Json.Serialization;

namespace YouTubeCreator.Models
{
	/// <summary>
	/// One request to any of the five Content Ideas tools. Which fields are
	/// required depends on <see cref="Tool"/>; ContentResearchService validates.
	/// </summary>
	public class ContentResearchRequest
	{
		/// <summary>youtube | instagram | shorts | niche</summary>
		public string Tool { get; set; } = "";

		/// <summary>
		/// ISO 3166-1 alpha-2 country code, e.g. "IN". Optional when the creator's
		/// own channel or page URL is given: it is then worked out from the channel.
		/// </summary>
		public string? Country { get; set; }

		public string? Category { get; set; }
		public string? Niche { get; set; }

		/// <summary>The creator's own YouTube channel URL.</summary>
		public string? ChannelUrl { get; set; }

		/// <summary>The creator's own Instagram page URL.</summary>
		public string? InstagramUrl { get; set; }

		public List<string>? CompetitorUrls { get; set; }
		public string? Language { get; set; }
		public string? TargetAudience { get; set; }

		/// <summary>Preferred content formats (Instagram and Niche Ideas tools).</summary>
		public List<string>? Formats { get; set; }

		public string? AdditionalContext { get; set; }
	}

	public class ContentResearchResponse
	{
		public string Tool { get; set; } = "";
		public string ToolName { get; set; } = "";
		public string ResearchDate { get; set; } = "";
		public string Country { get; set; } = "";
		public string CountryName { get; set; } = "";
		public string Language { get; set; } = "";

		/// <summary>Short overview of what the research found.</summary>
		public string Summary { get; set; } = "";

		/// <summary>Observations drawn from the research ("Research Insight").</summary>
		public List<string> Insights { get; set; } = new();

		public List<ContentSuggestion> Suggestions { get; set; } = new();

		/// <summary>
		/// The details the research used: the creator's own entries, with anything
		/// left blank filled in from their channel or page.
		/// </summary>
		public ResearchProfile Profile { get; set; } = new();

		/// <summary>The creator's own channel or page, as read directly by our server.</summary>
		public List<ChannelSnapshot> ChannelsRead { get; set; } = new();

		/// <summary>Whether each URL the user gave appears among the pages the research reached.</summary>
		public List<ReviewedUrl> SubmittedUrls { get; set; } = new();

		/// <summary>Honest notes on what could not be checked or found.</summary>
		public List<string> Limitations { get; set; } = new();

		/// <summary>How many distinct web pages the research returned.</summary>
		public int SourcesConsulted { get; set; }

		/// <summary>Suggestions removed because their links could not be verified or they failed the safety check.</summary>
		public int RemovedUnverified { get; set; }
		public int RemovedUnsafe { get; set; }

		public bool FromCache { get; set; }
		public string Disclaimer { get; set; } = "";
	}

	public class ContentSuggestion
	{
		/// <summary>"existing" = found online; "new" = an original idea informed by the research.</summary>
		public string Kind { get; set; } = "new";

		public string Title { get; set; } = "";
		public string Format { get; set; } = "";

		/// <summary>Seconds, when a duration applies (Shorts/Reels); 0 otherwise.</summary>
		public int DurationSeconds { get; set; }
		public string Duration { get; set; } = "";

		public string Hook { get; set; } = "";
		public string Concept { get; set; } = "";
		public List<string> Structure { get; set; } = new();
		public string VisualApproach { get; set; } = "";
		public string WhyItWorks { get; set; } = "";
		public string AudienceValue { get; set; } = "";
		public string Adaptation { get; set; } = "";
		public string UniqueAngle { get; set; } = "";
		public string TargetAudience { get; set; } = "";
		public string Language { get; set; } = "";
		public bool LanguageVerified { get; set; }
		public string ChannelName { get; set; } = "";

		/// <summary>Performance or relevance evidence as stated by a cited source.</summary>
		public string Evidence { get; set; } = "";
		public string PublishedDate { get; set; } = "";

		/// <summary>Only links that appeared in the research results.</summary>
		public List<SourceLink> Sources { get; set; } = new();
	}

	public class SourceLink
	{
		public string Url { get; set; } = "";
		public string Label { get; set; } = "";
	}

	public class ReviewedUrl
	{
		public string Url { get; set; } = "";

		/// <summary>"read" (opened directly by our server), "reviewed" (found in the research) or "not-verified".</summary>
		public string Status { get; set; } = "not-verified";
	}

	public class ResearchProfile
	{
		public string Country { get; set; } = "";
		public string CountryName { get; set; } = "";
		public string Category { get; set; } = "";
		public string Niche { get; set; } = "";
		public string Language { get; set; } = "";
		public string Audience { get; set; } = "";

		/// <summary>Which of the fields above were worked out from the channel rather than entered.</summary>
		public List<string> Detected { get; set; } = new();
	}

	/// <summary>What our server could read from a creator's own channel or page.</summary>
	public class ChannelSnapshot
	{
		/// <summary>"youtube" or "instagram".</summary>
		public string Platform { get; set; } = "";
		public string Url { get; set; } = "";
		public string Name { get; set; } = "";
		public string Description { get; set; } = "";
		public string Keywords { get; set; } = "";

		/// <summary>As the page shows it, e.g. "4.92 million subscribers" or "5 Followers, 11 Following, 234 Posts".</summary>
		public string Audience { get; set; } = "";
		public List<RecentUpload> Recent { get; set; } = new();
	}

	public class RecentUpload
	{
		public string Title { get; set; } = "";
		public string Url { get; set; } = "";
		public string Published { get; set; } = "";
	}

	// ---- Shape the model returns (strict JSON schema). Short-lived, internal. ----

	internal class RawResearch
	{
		[JsonPropertyName("summary")] public string Summary { get; set; } = "";
		[JsonPropertyName("insights")] public List<string> Insights { get; set; } = new();
		[JsonPropertyName("items")] public List<RawItem> Items { get; set; } = new();
		[JsonPropertyName("limitations")] public List<string> Limitations { get; set; } = new();
		[JsonPropertyName("profile")] public RawProfile Profile { get; set; } = new();
	}

	/// <summary>The creator's details as the model understood them from their channel.</summary>
	internal class RawProfile
	{
		[JsonPropertyName("country_code")] public string CountryCode { get; set; } = "";
		[JsonPropertyName("category")] public string Category { get; set; } = "";
		[JsonPropertyName("niche")] public string Niche { get; set; } = "";
		[JsonPropertyName("language")] public string Language { get; set; } = "";
		[JsonPropertyName("audience")] public string Audience { get; set; } = "";
	}

	internal class RawItem
	{
		[JsonPropertyName("kind")] public string Kind { get; set; } = "";
		[JsonPropertyName("title")] public string Title { get; set; } = "";
		[JsonPropertyName("format")] public string Format { get; set; } = "";
		[JsonPropertyName("duration_s")] public int DurationSeconds { get; set; }
		[JsonPropertyName("duration")] public string Duration { get; set; } = "";
		[JsonPropertyName("hook")] public string Hook { get; set; } = "";
		[JsonPropertyName("concept")] public string Concept { get; set; } = "";
		[JsonPropertyName("structure")] public List<string> Structure { get; set; } = new();
		[JsonPropertyName("visual")] public string Visual { get; set; } = "";
		[JsonPropertyName("why")] public string Why { get; set; } = "";
		[JsonPropertyName("audience_value")] public string AudienceValue { get; set; } = "";
		[JsonPropertyName("adaptation")] public string Adaptation { get; set; } = "";
		[JsonPropertyName("angle")] public string Angle { get; set; } = "";
		[JsonPropertyName("audience")] public string Audience { get; set; } = "";
		[JsonPropertyName("language")] public string Language { get; set; } = "";
		[JsonPropertyName("language_verified")] public bool LanguageVerified { get; set; }
		[JsonPropertyName("channel")] public string Channel { get; set; } = "";
		[JsonPropertyName("evidence")] public string Evidence { get; set; } = "";
		[JsonPropertyName("published")] public string Published { get; set; } = "";
		[JsonPropertyName("source_urls")] public List<string> SourceUrls { get; set; } = new();
	}
}
