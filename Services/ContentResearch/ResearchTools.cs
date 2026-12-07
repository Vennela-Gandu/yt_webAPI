namespace YouTubeCreator.Services.ContentResearch
{
	/// <summary>
	/// The four Content Ideas tools: their names, result limits and the
	/// tool-specific part of the research brief.
	/// </summary>
	public record ResearchTool(
		string Key,
		string Name,
		int MaxResults,
		string Brief,
		string FieldGuide)
	{
		// Which form fields the tool has (mirrors the website's form).
		public bool UsesChannelUrl => Key is not ResearchTools.Instagram;
		public bool UsesInstagramUrl => Key is ResearchTools.Instagram or ResearchTools.Shorts or ResearchTools.Niche;
		public bool UsesCategory => Key is ResearchTools.YouTube;
		public bool UsesAudience => Key is ResearchTools.Shorts or ResearchTools.Niche;
		public bool UsesFormats => Key is ResearchTools.Instagram or ResearchTools.Niche;

		/// <summary>"youtube", "instagram" or "either".</summary>
		public string CompetitorKind => Key switch
		{
			ResearchTools.YouTube => "youtube",
			ResearchTools.Instagram => "instagram",
			_ => "either"
		};
	}

	public static class ResearchTools
	{
		public const string YouTube = "youtube";
		public const string Instagram = "instagram";
		public const string Shorts = "shorts";
		public const string Niche = "niche";

		/// <summary>Shorts/Reels: nothing longer than three minutes.</summary>
		public const int MaxShortSeconds = 180;

		/// <summary>Every tool returns 3-5 ideas: enough to choose from, few enough to read.</summary>
		public const int MinResults = 3;
		public const int MaxResults = 5;

		// Briefs are kept short: they are sent with every research request.
		public static readonly IReadOnlyDictionary<string, ResearchTool> All =
			new Dictionary<string, ResearchTool>(StringComparer.OrdinalIgnoreCase)
			{
				[YouTube] = new(YouTube, "YouTube Content Suggestions", MaxResults,
					"Find YouTube content (topics, formats, playlists, recurring videos) that comparable channels in this country, " +
					"category, niche and language publish and that works for them. Weigh recency, repetition across channels and " +
					"views where shown (views alone prove little). Return existing content found (kind \"existing\") and new ideas " +
					"inspired by it (kind \"new\").",
					"title; channel (existing only); format (e.g. Long-form video, Playlist, Explainer); why; adaptation (how the user " +
					"could do it); evidence (views/count exactly as a source shows, else empty); published (latest upload date as shown, " +
					"YYYY-MM-DD, else empty). Leave hook, visual, angle, audience_value, structure empty; duration_s 0."),

				[Instagram] = new(Instagram, "Instagram Content Suggestions", MaxResults,
					"Suggest Instagram content (Reels, long-form videos, carousels, image posts, educational posts, Stories) based on " +
					"public creator pages in this country, niche and language, including the creator's and competitors' pages where " +
					"reachable. Note recurring themes and hooks. Use the preferred formats when given. All ideas are kind \"new\".",
					"title; format (Reel / Long-form video / Carousel / Image post / Educational post / Story); hook (opening line); why; " +
					"structure (key points or slides); language; language_verified (true only if confirmed in sources); source_urls. " +
					"Leave adaptation, channel, evidence, published empty; duration_s 0."),

				[Shorts] = new(Shorts, "Shorts/Reels Strategy", MaxResults,
					"Suggest short-form video ideas based on YouTube Shorts and Instagram Reels from the same country, niche and " +
					"language (a strict filter where verifiable): hooks, structures and editing that work for comparable creators. " +
					"Length: prefer under 30 s, then 30-59 s; 60-180 s only when needed; never over 180 s. Original adaptations only, " +
					"never copy another creator's script or branding. All ideas are kind \"new\".",
					"title; duration_s (max 180); duration (e.g. \"20-25 seconds\"); hook (first 1-3 s); concept; structure (beats); " +
					"visual (editing approach); evidence (as a source shows, else empty); source_urls (example Shorts/Reels). " +
					"Leave adaptation, angle, channel, published empty."),

				[Niche] = new(Niche, "Content Ideas for Niche Creators", MaxResults,
					"Find content opportunities for this niche in any format or length (long-form, short, tutorials, interviews, " +
					"documentaries, live, explainers, series, posts): proven formats and under-covered topics, from the creator's " +
					"content, competitors and audience questions. Use the preferred formats when given. All ideas are kind \"new\".",
					"title; format; duration (if relevant, else empty); audience; why (start with \"Evidence:\" or \"Hypothesis:\"); " +
					"angle (what makes it different); source_urls. Leave hook, visual, adaptation, channel, evidence, published empty; duration_s 0."),
			};
	}
}
