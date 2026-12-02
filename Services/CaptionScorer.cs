using System.Text;
using System.Text.RegularExpressions;
using YouTubeCreator.Models;

namespace YouTubeCreator.Services
{
	/// <summary>
	/// Rule-based Caption Optimization Score (0–100).
	///
	/// Every point comes from a measurable check on the caption text against the topic, the
	/// keywords, the target audience and the platform's guideline values in <see cref="PlatformGuidelines"/>.
	/// It does not call the AI, so the same caption always gets the same score.
	///
	/// Weights: primary keyword 25, searchability 20, platform suitability 20, readability 15,
	/// audience 10, engagement/CTA 10.
	///
	/// Deliberate rules: more hashtags never earn more points (only a count inside the platform's
	/// range and their relevance do); keyword stuffing caps the keyword score; engagement bait caps the
	/// engagement score; a missing CTA is not penalised for the Creative and Short &amp; Catchy styles.
	/// </summary>
	public static class CaptionScorer
	{
		public const string Disclaimer =
			"The Caption Optimization Score is an estimated internal content-quality score based on keyword use, " +
			"readability, platform guidelines, audience fit and calls to action. It does not predict or guarantee " +
			"search ranking, impressions, reach, views or engagement.";

		private static readonly HashSet<string> Stopwords = new(StringComparer.OrdinalIgnoreCase)
		{
			"a","an","the","and","or","but","if","then","so","to","of","in","on","at","by","for","with","from","into",
			"about","as","is","are","was","were","be","been","being","it","its","this","that","these","those","how",
			"what","why","when","where","who","which","your","you","our","we","i","my","me","us","they","them","their",
			"do","does","did","can","will","just","not","no","yes","all","any","more","most","some","such","than","too",
			"very","here","there","up","out","over","get","got","make","new","best","top","tips","guide","way","ways"
		};

		/// <summary>Hashtags that say nothing about a topic and are often seen as spammy.</summary>
		private static readonly HashSet<string> GenericHashtags = new(StringComparer.OrdinalIgnoreCase)
		{
			"love","instagood","photooftheday","viral","fyp","foryou","foryoupage","explore","explorepage","trending",
			"followforfollow","follow4follow","f4f","like4like","l4l","likeforlike","instadaily","picoftheday",
			"reels","reelsinstagram","tiktok","instagram","facebook","linkedin","twitter","post","goviral"
		};

		private static readonly string[] CommonCtaPhrases =
		{
			"comment","share","save","follow","subscribe","click","tap","link in bio","learn more","read more","read the",
			"check out","try","join","sign up","download","visit","watch","tell me","tell us","let me know","let us know",
			"drop a","dm","message","reply","repost","bookmark","what's your","whats your","what do you think","thoughts",
			"start","grab","book","register","shop","discover"
		};

		/// <summary>Artificial engagement asks that platforms demote and the score must not reward.</summary>
		private static readonly Regex EngagementBait = new(
			@"\b(tag\s+(\d+|two|three|five|a|your)\s+(friends?|people|someone)|(like|share|retweet|repost|save)\s+(this\s+|it\s+)?if\b|comment\s+[""'“]?\w+[""'”]?\s+if|" +
			@"type\s+[""'“]?\w+[""'”]?\s+(if|for|below)|follow\s*(for|4)\s*follow|like\s*(for|4)\s*like|f4f|l4l|" +
			@"double[-\s]?tap\s+if|you\s+won'?t\s+believe|share\s+(this\s+)?(with|to)\s+\d+\s+(friends|people|groups))",
			RegexOptions.IgnoreCase | RegexOptions.Compiled);

		private static readonly Regex WordRx = new(@"[\p{L}\p{M}\p{N}']+", RegexOptions.Compiled);
		private static readonly Regex HashtagOrUrlRx = new(@"(#[\p{L}\p{M}\p{N}_]+|https?://\S+|www\.\S+)", RegexOptions.Compiled);
		private static readonly Regex SentenceSplitRx = new(@"(?<=[.!?।])\s+|\n+", RegexOptions.Compiled);

		public static void Score(
			CaptionResult c,
			PlatformGuideline g,
			string topic,
			string? targetAudience,
			string? captionLength,
			string? language)
		{
			var text = (c.Caption ?? string.Empty).Trim();
			var prose = HashtagOrUrlRx.Replace(text, " ");
			var words = Words(prose);
			var tokens = ContentTokens(prose);
			var sentences = SentenceSplitRx.Split(prose)
				.Select(s => s.Trim())
				.Where(s => Words(s).Count > 0)
				.ToList();
			var firstSentence = sentences.FirstOrDefault() ?? string.Empty;
			var foldText = text.Length <= g.FoldChars ? text : text[..g.FoldChars];
			var foldTokens = ContentTokens(HashtagOrUrlRx.Replace(foldText, " "));
			var topicTokens = ContentTokens(topic).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
			var audienceTokens = ContentTokens(targetAudience ?? string.Empty).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
			var isEnglishLike = string.IsNullOrWhiteSpace(language) ||
				language.StartsWith("English", StringComparison.OrdinalIgnoreCase) ||
				language.Equals("Hinglish", StringComparison.OrdinalIgnoreCase);

			var hashtagsJoined = string.Join(" ", c.Hashtags);
			c.CharacterCount = text.Length;
			c.CharacterCountWithHashtags = c.Hashtags.Count == 0 ? text.Length : text.Length + 2 + hashtagsJoined.Length;
			c.CharacterLimit = g.MaxChars;
			var lengthForLimit = g.HashtagsCountTowardLimit ? c.CharacterCountWithHashtags : c.CharacterCount;

			var breakdown = new List<ScoreParameter>
			{
				ScorePrimaryKeyword(c, text, tokens, foldTokens, topicTokens),
				ScoreSearchability(c, text, tokens, topicTokens, g),
				ScorePlatform(c, text, firstSentence, lengthForLimit, g, captionLength),
				ScoreReadability(sentences, words, text),
				ScoreAudience(text, tokens, foldTokens, topicTokens, audienceTokens, targetAudience, isEnglishLike, language),
				ScoreEngagement(c, text, firstSentence, g)
			};

			c.ScoreBreakdown = breakdown;
			c.OptimizationScore = Math.Clamp(breakdown.Sum(p => p.Score), 0, 100);
			c.ImprovementSuggestions = breakdown
				.SelectMany(p => p.Suggestions)
				.Distinct()
				.ToList();
		}

		// ---------------------------------------------------------------- 1. Primary keyword (25)

		private static ScoreParameter ScorePrimaryKeyword(
			CaptionResult c, string text, List<string> tokens, List<string> foldTokens, List<string> topicTokens)
		{
			var p = new ScoreParameter { Key = "primaryKeyword", Name = "Primary Keyword Relevance", MaxScore = 25 };
			var notes = new List<string>();

			var primary = c.PrimaryKeywords.FirstOrDefault(k => !string.IsNullOrWhiteSpace(k)) ?? string.Empty;
			var kwTokens = ContentTokens(primary).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

			// A "primary keyword" that has nothing to do with the topic is no keyword: fall back to the topic.
			if (kwTokens.Count == 0 || (topicTokens.Count > 0 && Fraction(kwTokens, topicTokens) < 0.5))
			{
				if (kwTokens.Count > 0)
					p.Suggestions.Add("Choose a primary keyword that reflects the main topic; the topic words were used instead.");
				primary = string.Join(" ", topicTokens);
				kwTokens = topicTokens;
			}

			var inCaption = Fraction(kwTokens, tokens);
			var inFold = Fraction(kwTokens, foldTokens);
			var topicCoverage = topicTokens.Count == 0 ? 1.0 : Fraction(topicTokens, tokens);

			var presence = inCaption >= 0.99 ? 10 : inCaption >= 0.6 ? 7 : inCaption >= 0.3 ? 3 : 0;
			var opening = inFold >= 0.99 ? 8 : inFold >= 0.6 ? 6 : inFold >= 0.3 ? 3 : 0;
			var coverage = (int)Math.Round(topicCoverage * 7);
			var score = presence + opening + coverage;

			notes.Add(presence >= 10 ? $"The keyword \"{primary}\" appears in the caption."
				: presence > 0 ? $"Only part of the keyword \"{primary}\" appears in the caption."
				: $"The keyword \"{primary}\" does not appear in the caption.");
			notes.Add(opening >= 6 ? "It appears in the opening, before the platform's \"more\" cut."
				: "It is not in the opening the feed shows before the \"more\" cut.");
			notes.Add($"The caption covers {Math.Round(topicCoverage * 100)}% of the topic's key words.");

			if (presence < 10) p.Suggestions.Add($"Use the main keyword \"{primary}\" naturally in the caption.");
			if (opening < 6) p.Suggestions.Add("Add the main topic keyword naturally to the opening sentence.");
			if (coverage < 5) p.Suggestions.Add("Mention the core idea of your topic more directly.");

			if (IsStuffed(text, primary, tokens))
			{
				score = Math.Min(score, 10);
				notes.Add("Score capped: the keyword is repeated too often (keyword stuffing).");
				p.Suggestions.Add("Reduce repeated keywords; use the main keyword once or twice and vary the wording.");
			}

			p.Score = Math.Clamp(score, 0, p.MaxScore);
			p.Explanation = string.Join(" ", notes);
			return p;
		}

		private static bool IsStuffed(string text, string primary, List<string> tokens)
		{
			if (!string.IsNullOrWhiteSpace(primary) && primary.Length >= 3)
			{
				var occurrences = Regex.Matches(text, Regex.Escape(primary), RegexOptions.IgnoreCase).Count;
				if (occurrences > (text.Length < 300 ? 2 : 3)) return true;
			}
			if (tokens.Count >= 20)
			{
				var top = tokens.GroupBy(t => t, StringComparer.OrdinalIgnoreCase).Max(g => g.Count());
				if (top >= 4 && (double)top / tokens.Count > 0.12) return true;
			}
			return false;
		}

		// ---------------------------------------------------------------- 2. Searchability (20)

		private static ScoreParameter ScoreSearchability(
			CaptionResult c, string text, List<string> tokens, List<string> topicTokens, PlatformGuideline g)
		{
			var p = new ScoreParameter { Key = "searchability", Name = "Searchability", MaxScore = 20 };
			var notes = new List<string>();

			var related = c.RelatedKeywords.Where(k => !string.IsNullOrWhiteSpace(k)).ToList();
			var relatedUsed = related.Count(k => ContainsPhrase(text, tokens, k));
			var relatedPts = relatedUsed switch { 0 => 0, 1 => 6, 2 => 10, _ => 12 };
			notes.Add(related.Count == 0
				? "No related keywords were available to check."
				: $"{relatedUsed} of {related.Count} related keywords are used in the caption text.");
			if (relatedUsed < 2) p.Suggestions.Add("Work one or two related keywords into the caption so it is easier to find in search.");

			// Hashtags: relevance and a count inside the platform range. More hashtags never add points.
			var keywordTokens = topicTokens
				.Concat(c.PrimaryKeywords.SelectMany(ContentTokens))
				.Concat(related.SelectMany(ContentTokens))
				.Where(t => t.Length >= 3)
				.Distinct(StringComparer.OrdinalIgnoreCase)
				.ToList();
			var tags = c.Hashtags.Select(h => h.TrimStart('#').Trim()).Where(h => h.Length > 0).ToList();
			var relevant = tags.Count(t => !GenericHashtags.Contains(t) &&
				keywordTokens.Any(k => t.Contains(k, StringComparison.OrdinalIgnoreCase) ||
					(t.Length >= 4 && k.Contains(t, StringComparison.OrdinalIgnoreCase))));
			var relevancePts = tags.Count == 0 ? (g.MinHashtags == 0 ? 5 : 0) : (int)Math.Round(5.0 * relevant / tags.Count);

			int countPts;
			if (tags.Count > g.MaxHashtags)
			{
				countPts = 0;
				p.Suggestions.Add($"Use at most {g.MaxHashtags} hashtags on {g.Name}; extra hashtags add no value.");
			}
			else if (tags.Count < g.MinHashtags)
			{
				countPts = 1;
				p.Suggestions.Add($"Add {g.MinHashtags}–{g.MaxHashtags} topic-specific hashtags for {g.Name}.");
			}
			else countPts = 3;

			if (tags.Count > 0 && relevant < tags.Count)
				p.Suggestions.Add("Replace generic or irrelevant hashtags with topic-specific hashtags.");

			notes.Add(tags.Count == 0
				? $"No hashtags ({g.Name} range: {g.MinHashtags}–{g.MaxHashtags})."
				: $"{relevant} of {tags.Count} hashtags are topic-specific ({g.Name} range: {g.MinHashtags}–{g.MaxHashtags}).");

			p.Score = Math.Clamp(relatedPts + relevancePts + countPts, 0, p.MaxScore);
			p.Explanation = string.Join(" ", notes);
			return p;
		}

		// ---------------------------------------------------------------- 3. Platform suitability (20)

		private static ScoreParameter ScorePlatform(
			CaptionResult c, string text, string firstSentence, int lengthForLimit, PlatformGuideline g, string? captionLength)
		{
			var p = new ScoreParameter { Key = "platformSuitability", Name = "Platform Suitability", MaxScore = 20 };
			var notes = new List<string>();

			// Hard limit.
			var limitPts = lengthForLimit <= g.MaxChars ? 6 : 0;
			notes.Add(limitPts > 0
				? $"{lengthForLimit:N0} characters, within {g.Name}'s {g.MaxChars:N0}-character limit" + (g.HashtagsCountTowardLimit && c.Hashtags.Count > 0 ? " (hashtags included)." : ".")
				: $"{lengthForLimit:N0} characters, over {g.Name}'s {g.MaxChars:N0}-character limit.");
			if (limitPts == 0) p.Suggestions.Add($"Shorten the caption to fit {g.Name}'s {g.MaxChars:N0}-character limit.");

			// Recommended length for the chosen caption length (Short & Catchy is always judged as Short).
			var lengthChoice = c.VariationType == "Short & Catchy" ? "Short" : captionLength;
			var (min, max) = PlatformGuidelines.LengthRange(g, lengthChoice);
			var len = c.CharacterCount;
			int rangePts;
			if (len >= min && len <= max) rangePts = 6;
			else if (len >= min * 0.7 && len <= max * 1.3) rangePts = 3;
			else rangePts = 1;
			notes.Add($"Recommended {(lengthChoice ?? "Medium").ToLowerInvariant()} length on {g.Name} is {min}–{max} characters.");
			if (rangePts < 6)
				p.Suggestions.Add(len > max
					? $"Trim the caption toward {max} characters for a {(lengthChoice ?? "medium").ToLowerInvariant()} {g.Name} caption."
					: $"Expand the caption toward {min}–{max} characters for a {(lengthChoice ?? "medium").ToLowerInvariant()} {g.Name} caption.");

			// The first sentence should fit before the "more" cut.
			var hookPts = firstSentence.Length <= g.FoldChars ? 4 : 1;
			if (hookPts < 4) p.Suggestions.Add($"Shorten the first sentence so the hook fits in the first {g.FoldChars} characters shown in the feed.");

			// Formatting: emoji count, paragraph breaks, and wording that belongs to another platform.
			var emojis = CountEmojis(text);
			var formatPts = 0;
			if (emojis <= g.MaxEmojis) formatPts += 2;
			else p.Suggestions.Add($"Use fewer emojis (up to {g.MaxEmojis} suits {g.Name}).");
			if (text.Length <= g.LineBreakThreshold || text.Contains('\n')) formatPts += 2;
			else p.Suggestions.Add("Break the caption into short paragraphs with line breaks.");

			var foreign = ForeignPlatformPhrase(text, g.Name);
			if (foreign != null)
			{
				formatPts = Math.Max(0, formatPts - 2);
				p.Suggestions.Add($"Adapt the wording to {g.Name}: \"{foreign}\" belongs to a different platform.");
			}
			notes.Add($"{emojis} emoji(s); first sentence {firstSentence.Length} characters (feed cut at about {g.FoldChars}).");

			p.Score = Math.Clamp(limitPts + rangePts + hookPts + formatPts, 0, p.MaxScore);
			p.Explanation = string.Join(" ", notes);
			return p;
		}

		private static string? ForeignPlatformPhrase(string text, string platform)
		{
			var checks = new (string Phrase, string[] Allowed)[]
			{
				("link in bio", new[] { "Instagram", "TikTok" }),
				("retweet", new[] { "Twitter (X)" }),
				("duet", new[] { "TikTok" }),
				("stitch", new[] { "TikTok" }),
				("swipe up", new[] { "Instagram" })
			};
			foreach (var (phrase, allowed) in checks)
				if (!allowed.Contains(platform) && Regex.IsMatch(text, $@"\b{Regex.Escape(phrase)}\b", RegexOptions.IgnoreCase))
					return phrase;
			return null;
		}

		// ---------------------------------------------------------------- 4. Readability (15)

		private static ScoreParameter ScoreReadability(List<string> sentences, List<string> words, string text)
		{
			var p = new ScoreParameter { Key = "readability", Name = "Readability", MaxScore = 15 };

			var lengths = sentences.Select(s => Words(s).Count).ToList();
			var avg = lengths.Count == 0 ? 0 : lengths.Average();
			var longCount = lengths.Count(l => l > 30);

			var avgPts = avg <= 14 ? 7 : avg <= 20 ? 5 : avg <= 26 ? 3 : 1;
			var longPts = longCount == 0 ? 4 : longCount == 1 ? 2 : 0;

			var shouting = words.Count(w => w.Length >= 5 && w.Any(char.IsLetter) && w == w.ToUpperInvariant() && w != w.ToLowerInvariant()) > 2;
			var messyPunctuation = Regex.IsMatch(text, @"[!?]{2,}");
			var cleanPts = 4 - (shouting ? 2 : 0) - (messyPunctuation ? 2 : 0);

			if (avgPts < 7 || longPts < 4) p.Suggestions.Add("Improve readability by shortening long sentences.");
			if (shouting) p.Suggestions.Add("Avoid writing whole words in capitals.");
			if (messyPunctuation) p.Suggestions.Add("Use single punctuation marks instead of \"!!\" or \"??\".");

			p.Score = Math.Clamp(avgPts + longPts + cleanPts, 0, p.MaxScore);
			p.Explanation = $"{sentences.Count} sentence(s), averaging {Math.Round(avg, 1)} words; {longCount} sentence(s) over 30 words." +
				(shouting || messyPunctuation ? " Some capitals or punctuation make it harder to read." : " Clean capitalisation and punctuation.");
			return p;
		}

		// ---------------------------------------------------------------- 5. Audience relevance (10)

		private static ScoreParameter ScoreAudience(
			string text, List<string> tokens, List<string> foldTokens, List<string> topicTokens,
			List<string> audienceTokens, string? targetAudience, bool isEnglishLike, string? language)
		{
			var p = new ScoreParameter { Key = "audienceRelevance", Name = "Audience Relevance", MaxScore = 10 };
			var notes = new List<string>();

			int audiencePts;
			if (audienceTokens.Count > 0)
			{
				var mentioned = audienceTokens.Any(a => tokens.Any(t => TokenMatch(t, a)));
				audiencePts = mentioned ? 5 : 1;
				notes.Add(mentioned
					? $"Speaks to the target audience ({targetAudience})."
					: $"Does not mention or clearly address the target audience ({targetAudience}).");
				if (!mentioned) p.Suggestions.Add($"Make the caption speak directly to {targetAudience}.");
			}
			else
			{
				audiencePts = 4;
				notes.Add("No target audience was given, so audience fit was judged on the opening and tone only.");
			}

			int addressPts;
			if (!isEnglishLike)
			{
				addressPts = 2;
				notes.Add($"Direct address was not checked for {language}.");
			}
			else
			{
				var direct = Regex.IsMatch(text, @"\b(you|your|you're|youre|yourself|you'll)\b", RegexOptions.IgnoreCase);
				addressPts = direct ? 3 : 1;
				if (!direct) p.Suggestions.Add("Address the reader directly (\"you\", \"your\") to make it feel personal.");
			}

			var openingRelevant = foldTokens.Any(f => topicTokens.Concat(audienceTokens).Any(t => TokenMatch(f, t)));
			var openingPts = openingRelevant ? 2 : 0;
			if (!openingRelevant) p.Suggestions.Add("Make the opening line more relevant to the target audience.");
			notes.Add(openingRelevant ? "The opening is on-topic for the reader." : "The opening does not connect to the topic or audience.");

			p.Score = Math.Clamp(audiencePts + addressPts + openingPts, 0, p.MaxScore);
			p.Explanation = string.Join(" ", notes);
			return p;
		}

		// ---------------------------------------------------------------- 6. Engagement & CTA (10)

		private static ScoreParameter ScoreEngagement(CaptionResult c, string text, string firstSentence, PlatformGuideline g)
		{
			var p = new ScoreParameter { Key = "engagement", Name = "Engagement Potential", MaxScore = 10 };
			var notes = new List<string>();
			var ctaExpected = PlatformGuidelines.CtaExpected(c.VariationType);
			var hasCta = HasCta(text, c.Cta, g);

			int ctaPts;
			if (hasCta) { ctaPts = 5; notes.Add("Includes a clear call to action."); }
			else if (!ctaExpected) { ctaPts = 5; notes.Add($"No call to action, which is fine for a {c.VariationType} caption."); }
			else
			{
				ctaPts = 0;
				notes.Add("No call to action in the caption.");
				p.Suggestions.Add(string.IsNullOrWhiteSpace(c.Cta)
					? "Add a relevant CTA."
					: $"Add a relevant CTA, for example: \"{c.Cta}\".");
			}

			var firstWords = Words(firstSentence).Count;
			var strongHook = firstSentence.TrimEnd().EndsWith('?') || Regex.IsMatch(firstSentence, @"^\W*\d") || firstWords <= 12;
			var hookPts = strongHook ? 3 : firstWords <= 20 ? 1 : 0;
			if (hookPts < 3) p.Suggestions.Add("Open with a shorter, sharper hook: a question, a number or a bold statement.");
			notes.Add(strongHook ? "The opening works as a hook." : "The opening is long for a hook.");

			var invites = text.Contains('?') || Regex.IsMatch(text, @"\b(comment|tell (me|us)|share your|what's your|whats your|let (me|us) know|reply|thoughts)\b", RegexOptions.IgnoreCase);
			var conversationPts = invites || !ctaExpected ? 2 : 0;
			if (conversationPts == 0 && c.VariationType == "Engagement-Focused")
				p.Suggestions.Add("Invite a genuine response, such as a question about the reader's own experience.");

			var score = ctaPts + hookPts + conversationPts;
			if (EngagementBait.IsMatch(text))
			{
				score = Math.Min(score, 3);
				notes.Add("Score capped: the caption uses engagement bait.");
				p.Suggestions.Add("Remove artificial engagement asks (\"tag 3 friends\", \"like if…\"); ask a genuine question instead.");
			}

			p.Score = Math.Clamp(score, 0, p.MaxScore);
			p.Explanation = string.Join(" ", notes);
			return p;
		}

		private static bool HasCta(string text, string? cta, PlatformGuideline g)
		{
			foreach (var phrase in CommonCtaPhrases.Concat(g.CtaExamples))
				if (Regex.IsMatch(text, $@"\b{Regex.Escape(phrase)}\b", RegexOptions.IgnoreCase))
					return true;
			if (!string.IsNullOrWhiteSpace(cta))
			{
				var ctaTokens = ContentTokens(cta);
				if (ctaTokens.Count > 0 && Fraction(ctaTokens, ContentTokens(text)) >= 0.6) return true;
			}
			return false;
		}

		// ---------------------------------------------------------------- helpers

		internal static List<string> Words(string s) =>
			WordRx.Matches(s ?? string.Empty).Select(m => m.Value.Trim('\'')).Where(w => w.Length > 0).ToList();

		internal static List<string> ContentTokens(string s) =>
			Words(s).Select(w => w.ToLowerInvariant()).Where(w => w.Length > 1 && !Stopwords.Contains(w)).ToList();

		/// <summary>Loose match so "grow", "growing" and "growth" count as the same word.</summary>
		internal static bool TokenMatch(string a, string b)
		{
			if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase)) return true;
			if (a.Length < 4 || b.Length < 4) return false;
			var stemLen = Math.Min(a.Length, b.Length) >= 6 ? 5 : 4;
			return a.Length >= stemLen && b.Length >= stemLen &&
				string.Compare(a, 0, b, 0, stemLen, StringComparison.OrdinalIgnoreCase) == 0;
		}

		/// <summary>Share of <paramref name="needles"/> that appear (loosely) in <paramref name="haystack"/>.</summary>
		internal static double Fraction(List<string> needles, List<string> haystack)
		{
			if (needles.Count == 0) return 0;
			var hits = needles.Count(n => haystack.Any(h => TokenMatch(n, h)));
			return (double)hits / needles.Count;
		}

		private static bool ContainsPhrase(string text, List<string> tokens, string phrase)
		{
			if (text.Contains(phrase, StringComparison.OrdinalIgnoreCase)) return true;
			var phraseTokens = ContentTokens(phrase);
			return phraseTokens.Count > 0 && Fraction(phraseTokens, tokens) >= 0.99;
		}

		private static int CountEmojis(string text)
		{
			var count = 0;
			foreach (var rune in text.EnumerateRunes())
			{
				var v = rune.Value;
				if (v >= 0x1F300 && v <= 0x1FAFF || v >= 0x2600 && v <= 0x27BF || v >= 0x1F000 && v <= 0x1F2FF)
					count++;
			}
			return count;
		}

		/// <summary>Word-set overlap (0–1), used to reject a regenerated caption that only rewords the old one.</summary>
		public static double Similarity(string a, string b)
		{
			var sa = ContentTokens(a).ToHashSet(StringComparer.OrdinalIgnoreCase);
			var sb = ContentTokens(b).ToHashSet(StringComparer.OrdinalIgnoreCase);
			if (sa.Count == 0 || sb.Count == 0) return 0;
			var inter = sa.Count(sb.Contains);
			return (double)inter / (sa.Count + sb.Count - inter);
		}
	}
}
