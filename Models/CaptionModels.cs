using System.Text.Json.Serialization;

namespace YouTubeCreator.Models
{
	/// <summary>Request for the multi-platform caption generator (POST api/captions/generate).</summary>
	public class CaptionGenerateRequest
	{
		public string Topic { get; set; } = string.Empty;
		public List<string> Platforms { get; set; } = new();
		public string? ContentType { get; set; }
		public string? Tone { get; set; }
		public string? Language { get; set; }
		public string? TargetAudience { get; set; }
		public string? CaptionLength { get; set; }
		public int NumberOfCaptions { get; set; } = 5;
	}

	/// <summary>Request to regenerate one caption card (POST api/captions/regenerate).</summary>
	public class CaptionRegenerateRequest
	{
		public string? CaptionId { get; set; }
		public string Topic { get; set; } = string.Empty;
		public string Platform { get; set; } = string.Empty;
		public string VariationType { get; set; } = string.Empty;
		public string? PreviousCaption { get; set; }
		public string? ContentType { get; set; }
		public string? Tone { get; set; }
		public string? Language { get; set; }
		public string? TargetAudience { get; set; }
		public string? CaptionLength { get; set; }
		public string? GuidelineVersion { get; set; }
	}

	public class CaptionGenerateResponse
	{
		[JsonPropertyName("topic")] public string Topic { get; set; } = string.Empty;
		[JsonPropertyName("guidelineVersion")] public string GuidelineVersion { get; set; } = string.Empty;
		[JsonPropertyName("platforms")] public List<PlatformCaptionSet> Platforms { get; set; } = new();
		[JsonPropertyName("scoreDisclaimer")] public string ScoreDisclaimer { get; set; } = string.Empty;
	}

	/// <summary>The captions for one platform. A failed platform has Success = false and no captions.</summary>
	public class PlatformCaptionSet
	{
		[JsonPropertyName("platform")] public string Platform { get; set; } = string.Empty;
		[JsonPropertyName("success")] public bool Success { get; set; }
		[JsonPropertyName("error")] public string? Error { get; set; }
		[JsonPropertyName("guidelineVersion")] public string GuidelineVersion { get; set; } = string.Empty;
		[JsonPropertyName("captions")] public List<CaptionResult> Captions { get; set; } = new();
	}

	public class CaptionResult
	{
		[JsonPropertyName("platform")] public string Platform { get; set; } = string.Empty;
		[JsonPropertyName("captionId")] public string CaptionId { get; set; } = string.Empty;
		[JsonPropertyName("variationType")] public string VariationType { get; set; } = string.Empty;
		[JsonPropertyName("caption")] public string Caption { get; set; } = string.Empty;
		[JsonPropertyName("primaryKeywords")] public List<string> PrimaryKeywords { get; set; } = new();
		[JsonPropertyName("relatedKeywords")] public List<string> RelatedKeywords { get; set; } = new();
		[JsonPropertyName("hashtags")] public List<string> Hashtags { get; set; } = new();
		[JsonPropertyName("cta")] public string Cta { get; set; } = string.Empty;
		[JsonPropertyName("characterCount")] public int CharacterCount { get; set; }
		[JsonPropertyName("characterCountWithHashtags")] public int CharacterCountWithHashtags { get; set; }
		[JsonPropertyName("characterLimit")] public int CharacterLimit { get; set; }
		[JsonPropertyName("optimizationScore")] public int OptimizationScore { get; set; }
		[JsonPropertyName("scoreBreakdown")] public List<ScoreParameter> ScoreBreakdown { get; set; } = new();
		[JsonPropertyName("improvementSuggestions")] public List<string> ImprovementSuggestions { get; set; } = new();
		[JsonPropertyName("guidelineVersion")] public string GuidelineVersion { get; set; } = string.Empty;
	}

	public class ScoreParameter
	{
		[JsonPropertyName("key")] public string Key { get; set; } = string.Empty;
		[JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
		[JsonPropertyName("score")] public int Score { get; set; }
		[JsonPropertyName("maxScore")] public int MaxScore { get; set; }
		[JsonPropertyName("explanation")] public string Explanation { get; set; } = string.Empty;
		[JsonPropertyName("suggestions")] public List<string> Suggestions { get; set; } = new();
	}

	/// <summary>
	/// What the model returns, before the server measures and scores it. Short keys and
	/// set-level keywords keep the output small: the keywords are written once per platform,
	/// not repeated for every caption.
	/// </summary>
	public class RawCaptionSet
	{
		/// <summary>Main keyword phrase, taken from the topic.</summary>
		[JsonPropertyName("pk")] public string? PrimaryKeyword { get; set; }
		/// <summary>Related search phrases.</summary>
		[JsonPropertyName("rk")] public List<string>? RelatedKeywords { get; set; }
		/// <summary>One item per requested style, in the requested order.</summary>
		[JsonPropertyName("items")] public List<RawCaption>? Items { get; set; }
	}

	public class RawCaption
	{
		[JsonPropertyName("c")] public string? Caption { get; set; }
		[JsonPropertyName("h")] public List<string>? Hashtags { get; set; }
		[JsonPropertyName("cta")] public string? Cta { get; set; }
	}
}
