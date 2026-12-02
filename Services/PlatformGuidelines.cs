namespace YouTubeCreator.Services
{
	/// <summary>
	/// Per-platform caption rules used both to steer generation and to score platform suitability.
	///
	/// These are the guideline values the tool works to. When a platform changes its limits
	/// (caption length, hashtag cap, "see more" fold), update the numbers here AND bump
	/// <see cref="PlatformGuidelines.Version"/> so results show which rule set scored them.
	/// </summary>
	public sealed record PlatformGuideline(
		string Name,
		// Hard caption limit in characters.
		int MaxChars,
		// Whether hashtags count toward <see cref="MaxChars"/> (true on X).
		bool HashtagsCountTowardLimit,
		// Roughly where the feed truncates with "more" / "see more".
		int FoldChars,
		int MinHashtags,
		int MaxHashtags,
		int MaxEmojis,
		// Captions longer than this should be split into short paragraphs.
		int LineBreakThreshold,
		// Recommended caption length ranges (min, max) for Short / Medium / Long.
		(int Min, int Max) Short,
		(int Min, int Max) Medium,
		(int Min, int Max) Long,
		// Style notes passed to the model.
		string StyleNotes,
		// CTA phrases that suit this platform; also used to detect a CTA.
		string[] CtaExamples);

	public static class PlatformGuidelines
	{
		/// <summary>Version of the rule set below. Bump whenever any number or note changes.</summary>
		public const string Version = "2026.12.2";

		public static readonly string[] VariationTypes =
		{
			"SEO-Optimized",
			"Engagement-Focused",
			"Creative",
			"Professional / Informative",
			"Short & Catchy"
		};

		/// <summary>
		/// The styles a generate request produces, in order (max 3 captions per platform).
		/// Regeneration still accepts any of <see cref="VariationTypes"/>.
		/// </summary>
		public static readonly string[] GenerationVariations = { "SEO-Optimized", "Engagement-Focused", "Short & Catchy" };

		public const int MaxCaptionsPerPlatform = 3;

		/// <summary>The platform-neutral set. It cannot be combined with specific platforms.</summary>
		public const string GeneralPlatform = "General";

		public static readonly string[] CaptionLengths = { "Short", "Medium", "Long" };

		private static readonly Dictionary<string, PlatformGuideline> _byName =
			new(StringComparer.OrdinalIgnoreCase)
			{
				["Instagram"] = new PlatformGuideline(
					"Instagram", MaxChars: 2200, HashtagsCountTowardLimit: true, FoldChars: 125,
					MinHashtags: 3, MaxHashtags: 5, MaxEmojis: 6, LineBreakThreshold: 300,
					Short: (40, 125), Medium: (125, 500), Long: (500, 1500),
					StyleNotes: "Visual, personal, conversational; short paragraphs; Instagram search reads captions, so use the keyword naturally.",
					CtaExamples: new[] { "save this", "share this", "comment", "link in bio", "follow", "tag", "send this", "tell me" }),

				["Facebook"] = new PlatformGuideline(
					"Facebook", MaxChars: 63206, HashtagsCountTowardLimit: false, FoldChars: 125,
					MinHashtags: 0, MaxHashtags: 3, MaxEmojis: 4, LineBreakThreshold: 300,
					Short: (40, 100), Medium: (100, 300), Long: (300, 800),
					StyleNotes: "Conversational and community-focused; lead with the point; questions that spark real discussion.",
					CtaExamples: new[] { "comment", "share", "tell us", "let us know", "learn more", "read more", "join", "visit", "what do you think" }),

				["LinkedIn"] = new PlatformGuideline(
					"LinkedIn", MaxChars: 3000, HashtagsCountTowardLimit: true, FoldChars: 210,
					MinHashtags: 1, MaxHashtags: 5, MaxEmojis: 3, LineBreakThreshold: 300,
					Short: (80, 300), Medium: (300, 1300), Long: (1300, 2600),
					StyleNotes: "Professional and insight-led; strong first line; short paragraphs with line breaks; a practical takeaway; minimal emojis, no slang.",
					CtaExamples: new[] { "share your", "what's your", "let me know", "comment", "connect", "follow", "read more", "learn more", "repost", "thoughts" }),

				["TikTok"] = new PlatformGuideline(
					"TikTok", MaxChars: 4000, HashtagsCountTowardLimit: true, FoldChars: 100,
					MinHashtags: 3, MaxHashtags: 5, MaxEmojis: 5, LineBreakThreshold: 300,
					Short: (20, 100), Medium: (100, 300), Long: (300, 800),
					StyleNotes: "Punchy, casual, trend-aware; hook in the first words; state the topic keyword plainly for TikTok search.",
					CtaExamples: new[] { "follow", "comment", "watch till", "save", "share", "duet", "stitch", "part 2", "try this" }),

				["Twitter (X)"] = new PlatformGuideline(
					"Twitter (X)", MaxChars: 280, HashtagsCountTowardLimit: true, FoldChars: 280,
					MinHashtags: 0, MaxHashtags: 2, MaxEmojis: 3, LineBreakThreshold: 1000,
					Short: (30, 100), Medium: (100, 200), Long: (200, 260),
					StyleNotes: "Concise and direct; one clear idea; no filler.",
					CtaExamples: new[] { "reply", "repost", "retweet", "follow", "thoughts", "agree", "read", "thread", "bookmark" }),

				["General"] = new PlatformGuideline(
					"General", MaxChars: 2200, HashtagsCountTowardLimit: false, FoldChars: 125,
					MinHashtags: 0, MaxHashtags: 5, MaxEmojis: 5, LineBreakThreshold: 300,
					Short: (40, 125), Medium: (125, 400), Long: (400, 900),
					StyleNotes: "Platform-neutral for cross-posting; plain language; no platform-specific phrases (link in bio, retweet, duet).",
					CtaExamples: new[] { "comment", "share", "save", "follow", "learn more", "let us know", "tell us", "try" })
			};

		/// <summary>Canonical names, in display order.</summary>
		public static readonly string[] Platforms = { "Instagram", "Facebook", "LinkedIn", "TikTok", "Twitter (X)", "General" };

		private static readonly Dictionary<string, string> _aliases = new(StringComparer.OrdinalIgnoreCase)
		{
			["twitter"] = "Twitter (X)",
			["x"] = "Twitter (X)",
			["twitter/x"] = "Twitter (X)",
			["twitter (x)"] = "Twitter (X)"
		};

		/// <summary>Returns the canonical platform name, or null if it is not a supported platform.</summary>
		public static string? Normalize(string? platform)
		{
			if (string.IsNullOrWhiteSpace(platform)) return null;
			var p = platform.Trim();
			if (_aliases.TryGetValue(p, out var alias)) return alias;
			return _byName.TryGetValue(p, out var g) ? g.Name : null;
		}

		public static PlatformGuideline Get(string platform) => _byName[Normalize(platform)!];

		public static (int Min, int Max) LengthRange(PlatformGuideline g, string? captionLength) =>
			(captionLength ?? "Medium").ToLowerInvariant() switch
			{
				"short" => g.Short,
				"long" => g.Long,
				_ => g.Medium
			};

		public static string? NormalizeVariation(string? variation)
		{
			if (string.IsNullOrWhiteSpace(variation)) return null;
			return VariationTypes.FirstOrDefault(v => string.Equals(v, variation.Trim(), StringComparison.OrdinalIgnoreCase));
		}

		/// <summary>Variations where a call to action is expected. The others are not penalised without one.</summary>
		public static bool CtaExpected(string variation) =>
			variation is "SEO-Optimized" or "Engagement-Focused" or "Professional / Informative";
	}
}
