using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using YouTubeCreator.Models;

namespace YouTubeCreator.Services
{
	public interface ICaptionGenerationService
	{
		Task<CaptionGenerateResponse> GenerateAsync(CaptionGenerateRequest request, CancellationToken ct);
		Task<CaptionResult> RegenerateAsync(CaptionRegenerateRequest request, CancellationToken ct);
	}

	/// <summary>Thrown for a request the client must fix (mapped to HTTP 400).</summary>
	public class CaptionValidationException : Exception
	{
		public CaptionValidationException(string message) : base(message) { }
	}

	/// <summary>
	/// Multi-platform caption generator. Each platform is a separate AI call, run in parallel
	/// (bounded) and failing independently, so one platform's error never loses another's results.
	/// Captions are measured and scored on the server by <see cref="CaptionScorer"/>.
	/// </summary>
	public class CaptionGenerationService : ICaptionGenerationService
	{
		public static readonly string[] ContentTypes =
			{ "Post", "Reel / Short Video", "Story", "Carousel", "Video", "Article", "Announcement", "Product Promotion" };

		public static readonly string[] Tones =
			{ "Informative", "Friendly", "Professional", "Casual", "Funny", "Inspirational", "Persuasive", "Emotional" };

		public static readonly string[] Languages =
		{
			"English", "Hindi", "Hinglish", "Telugu", "Tamil", "Kannada", "Malayalam", "Marathi", "Bengali",
			"Gujarati", "Punjabi", "Spanish", "French", "German", "Portuguese", "Arabic"
		};

		private const string Model = "gpt-4.1-mini";
		private const int MaxTopicLength = 300;
		private const int MaxAudienceLength = 100;
		private static readonly TimeSpan CallTimeout = TimeSpan.FromSeconds(75);

		/// <summary>Caps concurrent OpenAI calls from this feature across all users.</summary>
		private static readonly SemaphoreSlim _concurrency = new(4, 4);

		private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

		private readonly IConfiguration _configuration;
		private readonly IHttpClientFactory _httpClientFactory;
		private readonly ILogger<CaptionGenerationService> _logger;

		public CaptionGenerationService(
			IConfiguration configuration,
			IHttpClientFactory httpClientFactory,
			ILogger<CaptionGenerationService> logger)
		{
			_configuration = configuration;
			_httpClientFactory = httpClientFactory;
			_logger = logger;
		}

		// ================================================================ generate

		public async Task<CaptionGenerateResponse> GenerateAsync(CaptionGenerateRequest request, CancellationToken ct)
		{
			var opts = Validate(request.Topic, request.ContentType, request.Tone, request.Language, request.TargetAudience, request.CaptionLength);

			var platforms = new List<string>();
			foreach (var raw in request.Platforms ?? new List<string>())
			{
				var name = PlatformGuidelines.Normalize(raw)
					?? throw new CaptionValidationException($"Unsupported platform: \"{raw}\". Choose from {string.Join(", ", PlatformGuidelines.Platforms)}.");
				if (!platforms.Contains(name)) platforms.Add(name);
			}
			if (platforms.Count == 0)
				throw new CaptionValidationException("Select at least one platform.");
			if (platforms.Contains(PlatformGuidelines.GeneralPlatform) && platforms.Count > 1)
				throw new CaptionValidationException("General is a platform-neutral set and can't be combined with specific platforms. Select General on its own, or pick specific platforms.");

			var count = Math.Clamp(request.NumberOfCaptions <= 0 ? PlatformGuidelines.MaxCaptionsPerPlatform : request.NumberOfCaptions,
				1, PlatformGuidelines.MaxCaptionsPerPlatform);
			var apiKey = RequireApiKey();

			// Keep the platforms in the order the UI shows them.
			platforms = PlatformGuidelines.Platforms.Where(platforms.Contains).ToList();

			var sets = await Task.WhenAll(platforms.Select(p => GeneratePlatformAsync(p, opts, count, apiKey, ct)));

			return new CaptionGenerateResponse
			{
				Topic = opts.Topic,
				GuidelineVersion = PlatformGuidelines.Version,
				Platforms = sets.ToList(),
				ScoreDisclaimer = CaptionScorer.Disclaimer
			};
		}

		private async Task<PlatformCaptionSet> GeneratePlatformAsync(
			string platform, CaptionOptions opts, int count, string apiKey, CancellationToken ct)
		{
			var set = new PlatformCaptionSet { Platform = platform, GuidelineVersion = PlatformGuidelines.Version };
			var g = PlatformGuidelines.Get(platform);
			var variations = PlatformGuidelines.GenerationVariations.Take(count).ToList();

			try
			{
				var prompt = BuildGeneratePrompt(g, opts, variations);
				RawCaptionSet? parsed = null;

				// One retry if the model returns too few captions.
				for (var attempt = 1; attempt <= 2; attempt++)
				{
					parsed = await CallModelAsync(prompt, MaxTokens(opts.CaptionLength, count), 0.8, apiKey, ct);
					var usable = parsed?.Items?.Count(c => !string.IsNullOrWhiteSpace(c.Caption)) ?? 0;
					if (usable >= count) break;
					_logger.LogWarning("Caption generation for {Platform} returned {Usable}/{Count} captions (attempt {Attempt}).", platform, usable, count, attempt);
				}

				// Items come back in the order the styles were requested.
				var items = (parsed?.Items ?? new List<RawCaption>())
					.Where(c => !string.IsNullOrWhiteSpace(c.Caption))
					.Take(count)
					.ToList();
				if (items.Count == 0)
					throw new InvalidOperationException("The AI returned no captions.");

				set.Captions = items
					.Select((raw, i) => BuildResult(raw, variations[i], parsed!, g, opts, captionId: null))
					.ToList();
				set.Success = true;
				if (set.Captions.Count < count)
					set.Error = $"Only {set.Captions.Count} of {count} captions could be generated.";
			}
			catch (OperationCanceledException) when (ct.IsCancellationRequested)
			{
				throw;
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "Caption generation failed for {Platform}", platform);
				set.Success = false;
				set.Error = FriendlyError(ex);
			}

			return set;
		}

		// ================================================================ regenerate one caption

		public async Task<CaptionResult> RegenerateAsync(CaptionRegenerateRequest request, CancellationToken ct)
		{
			var opts = Validate(request.Topic, request.ContentType, request.Tone, request.Language, request.TargetAudience, request.CaptionLength);
			var platform = PlatformGuidelines.Normalize(request.Platform)
				?? throw new CaptionValidationException($"Unsupported platform: \"{request.Platform}\".");
			var variation = PlatformGuidelines.NormalizeVariation(request.VariationType)
				?? throw new CaptionValidationException($"Unknown caption variation: \"{request.VariationType}\".");
			var previous = Clip(request.PreviousCaption, 3000);
			var apiKey = RequireApiKey();
			var g = PlatformGuidelines.Get(platform);

			if (!string.IsNullOrEmpty(request.GuidelineVersion) && request.GuidelineVersion != PlatformGuidelines.Version)
				_logger.LogInformation("Regenerating with guideline version {Current} (client had {Client}).", PlatformGuidelines.Version, request.GuidelineVersion);

			RawCaptionSet? bestSet = null;
			RawCaption? best = null;
			for (var attempt = 1; attempt <= 2; attempt++)
			{
				var prompt = BuildRegeneratePrompt(g, opts, variation, previous, strict: attempt > 1);
				var parsed = await CallModelAsync(prompt, MaxTokens(opts.CaptionLength, 1), 0.95, apiKey, ct);
				var candidate = parsed?.Items?.FirstOrDefault(c => !string.IsNullOrWhiteSpace(c.Caption));
				if (candidate == null) continue;
				(bestSet, best) = (parsed, candidate);

				// Reject a near-copy of the caption the user wanted replaced.
				if (string.IsNullOrWhiteSpace(previous) || CaptionScorer.Similarity(candidate.Caption!, previous) < 0.5)
					break;
				_logger.LogInformation("Regenerated {Platform} caption was too similar to the previous one; retrying.", platform);
			}

			if (best == null || bestSet == null)
				throw new InvalidOperationException("The AI returned no caption.");

			return BuildResult(best, variation, bestSet, g, opts, request.CaptionId);
		}

		// ================================================================ result building

		private static CaptionResult BuildResult(
			RawCaption raw, string variation, RawCaptionSet set, PlatformGuideline g, CaptionOptions opts, string? captionId)
		{
			var result = new CaptionResult
			{
				Platform = g.Name,
				CaptionId = string.IsNullOrWhiteSpace(captionId) ? NewCaptionId(g.Name) : captionId!,
				VariationType = variation,
				Caption = (raw.Caption ?? string.Empty).Trim(),
				PrimaryKeywords = CleanList(new List<string> { set.PrimaryKeyword ?? string.Empty }, 1),
				RelatedKeywords = CleanList(set.RelatedKeywords, 6),
				Hashtags = CleanHashtags(raw.Hashtags),
				Cta = (raw.Cta ?? string.Empty).Trim(),
				GuidelineVersion = PlatformGuidelines.Version
			};
			EnforceHardLimit(result, g);
			CaptionScorer.Score(result, g, opts.Topic, opts.TargetAudience, opts.CaptionLength, opts.Language);
			return result;
		}

		/// <summary>
		/// The model can't count characters exactly, so the platform's hard limit is enforced here
		/// instead of paying for another AI call: drop trailing hashtags first, then, only if the
		/// caption alone is still too long, cut back to the last complete sentence that fits.
		/// </summary>
		private static void EnforceHardLimit(CaptionResult c, PlatformGuideline g)
		{
			int Total() => c.Caption.Length + (g.HashtagsCountTowardLimit && c.Hashtags.Count > 0 ? 1 + string.Join(" ", c.Hashtags).Length : 0);

			while (Total() > g.MaxChars && g.HashtagsCountTowardLimit && c.Hashtags.Count > 0)
				c.Hashtags.RemoveAt(c.Hashtags.Count - 1);

			if (c.Caption.Length <= g.MaxChars) return;

			var cut = c.Caption[..g.MaxChars];
			var lastSentence = cut.LastIndexOfAny(new[] { '.', '!', '?', '\n' });
			c.Caption = lastSentence >= g.MaxChars / 2
				? cut[..(lastSentence + 1)].TrimEnd()
				: cut[..Math.Max(0, cut.LastIndexOf(' '))].TrimEnd() + "…";
		}

		private static string NewCaptionId(string platform) =>
			$"{Regex.Replace(platform.ToLowerInvariant(), "[^a-z]", "")}-{Guid.NewGuid():N}";

		private static List<string> CleanList(List<string>? items, int max) =>
			(items ?? new List<string>())
				.Select(s => (s ?? string.Empty).Trim())
				.Where(s => s.Length > 0)
				.Distinct(StringComparer.OrdinalIgnoreCase)
				.Take(max)
				.ToList();

		private static List<string> CleanHashtags(List<string>? tags) =>
			(tags ?? new List<string>())
				.Select(t => Regex.Replace((t ?? string.Empty).Trim(), @"\s+", ""))
				.Where(t => t.Trim('#').Length > 0)
				.Select(t => "#" + t.TrimStart('#'))
				.Distinct(StringComparer.OrdinalIgnoreCase)
				.Take(30)
				.ToList();

		// ================================================================ prompts
		//
		// Kept deliberately terse: every line carries a rule the output is scored on, and nothing is
		// said twice. The JSON shape is enforced by the strict schema in CallModelAsync, so the prompt
		// only names the fields.

		private static string BuildGeneratePrompt(PlatformGuideline g, CaptionOptions o, List<string> variations)
		{
			var sb = new StringBuilder();
			sb.AppendLine($"Write {variations.Count} {g.Name} captions, one per style, in this order:");
			for (var i = 0; i < variations.Count; i++)
				sb.AppendLine($"{i + 1}. {variations[i]}: {VariationBrief(variations[i], g.Short.Max)}");
			AppendBrief(sb, g, o);
			if (variations.Count > 1)
				sb.AppendLine("Each caption must differ in angle, hook and structure.");
			AppendOutput(sb, variations.Count);
			return sb.ToString();
		}

		private static string BuildRegeneratePrompt(PlatformGuideline g, CaptionOptions o, string variation, string? previous, bool strict)
		{
			var sb = new StringBuilder();
			sb.AppendLine($"Write 1 new {g.Name} caption. Style: {variation}: {VariationBrief(variation, g.Short.Max)}");
			if (!string.IsNullOrWhiteSpace(previous))
			{
				sb.AppendLine($"Rejected caption, write something completely different (new hook, angle, structure, wording): \"{previous}\"");
				if (strict)
					sb.AppendLine("Your last attempt was too close to it. Start from a different idea.");
			}
			AppendBrief(sb, g, o);
			AppendOutput(sb, 1);
			return sb.ToString();
		}

		private static void AppendBrief(StringBuilder sb, PlatformGuideline g, CaptionOptions o)
		{
			var (min, max) = PlatformGuidelines.LengthRange(g, o.CaptionLength);
			var audience = string.IsNullOrWhiteSpace(o.TargetAudience) ? "" : $" | Audience: \"{o.TargetAudience}\"";
			var hashtags = g.MaxHashtags == 0 ? "no hashtags" : $"{g.MinHashtags}–{g.MaxHashtags} topic-specific hashtags (no #viral/#fyp)";
			var ctas = string.Join(", ", g.CtaExamples.Take(3).Select(c => $"\"{c}\""));

			sb.AppendLine($"Topic: \"{o.Topic}\"");
			sb.AppendLine($"{o.ContentType} | {o.Tone} tone | Write in {o.Language}{audience} | ~{min}–{max} chars excl. hashtags");
			sb.AppendLine($"{g.Name}: {g.StyleNotes} Max {g.MaxChars} chars{(g.HashtagsCountTowardLimit ? " incl. hashtags" : "")}. " +
				$"First sentence ≤{g.FoldChars} chars. ≤{g.MaxEmojis} emojis. {hashtags}. CTAs that fit: {ctas}.");
			// Tight limits (X) are easy to overshoot once hashtags are added, so state the total explicitly.
			if (g.HashtagsCountTowardLimit && g.MaxChars <= 500)
				sb.AppendLine($"HARD LIMIT: caption + space + hashtags must total ≤{g.MaxChars} characters. Keep each caption under {g.MaxChars - 40} chars.");
			sb.AppendLine("Rules: main keyword at most twice; no engagement bait (\"tag 3 friends\", \"like/share/retweet if…\"), clickbait or invented stats; " +
				"hashtags only in h; a CTA goes inside the caption; \\n for line breaks.");
		}

		private static string VariationBrief(string variation, int shortMax) => variation switch
		{
			"SEO-Optimized" => "main keyword in the first sentence, 2–3 related keywords, a CTA",
			"Engagement-Focused" => "hook or genuine question that invites replies, a CTA",
			"Creative" => "story, wordplay or a fresh angle; CTA optional",
			"Professional / Informative" => "credible, gives a useful fact or takeaway, a CTA",
			"Short & Catchy" => $"1–2 punchy lines under {shortMax} chars; CTA optional",
			_ => string.Empty
		};

		private static void AppendOutput(StringBuilder sb, int count) =>
			sb.AppendLine($"Output: pk = main keyword phrase from the topic; rk = 3–5 related search phrases; " +
				$"items = {count} × (c = caption, h = hashtags, cta = CTA of ≤8 words).");

		/// <summary>Output cap. Generous enough never to cut off valid JSON; billing is on tokens actually used.</summary>
		private static int MaxTokens(string captionLength, int count)
		{
			var perCaption = captionLength switch { "Short" => 150, "Long" => 750, _ => 350 };
			return Math.Clamp(perCaption * count + 150, 400, 4000);
		}

		/// <summary>Strict JSON schema for the model output: enforces the shape so no tokens go on describing it.</summary>
		private static readonly object OutputSchema = new
		{
			type = "object",
			additionalProperties = false,
			required = new[] { "pk", "rk", "items" },
			properties = new
			{
				pk = new { type = "string" },
				rk = new { type = "array", items = new { type = "string" } },
				items = new
				{
					type = "array",
					items = new
					{
						type = "object",
						additionalProperties = false,
						required = new[] { "c", "h", "cta" },
						properties = new
						{
							c = new { type = "string" },
							h = new { type = "array", items = new { type = "string" } },
							cta = new { type = "string" }
						}
					}
				}
			}
		};

		// ================================================================ OpenAI

		private async Task<RawCaptionSet?> CallModelAsync(string prompt, int maxTokens, double temperature, string apiKey, CancellationToken ct)
		{
			await _concurrency.WaitAsync(ct);
			try
			{
				const int maxAttempts = 3;
				for (var attempt = 1; ; attempt++)
				{
					using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
					timeout.CancelAfter(CallTimeout);

					var client = _httpClientFactory.CreateClient();
					client.Timeout = Timeout.InfiniteTimeSpan; // governed by the token above
					using var message = new HttpRequestMessage(HttpMethod.Post, "https://api.openai.com/v1/responses");
					message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
					message.Content = new StringContent(JsonSerializer.Serialize(new
					{
						model = Model,
						input = new object[]
						{
							new { role = "system", content = "You are an expert social media copywriter." },
							new { role = "user", content = prompt }
						},
						text = new { format = new { type = "json_schema", name = "captions", strict = true, schema = OutputSchema } },
						max_output_tokens = maxTokens,
						temperature
					}), Encoding.UTF8, "application/json");

					HttpResponseMessage response;
					try
					{
						response = await client.SendAsync(message, timeout.Token);
					}
					catch (OperationCanceledException) when (!ct.IsCancellationRequested)
					{
						if (attempt < maxAttempts) continue;
						throw new TimeoutException("The AI service took too long to respond.");
					}

					using (response)
					{
						var body = await response.Content.ReadAsStringAsync(timeout.Token);

						if (response.StatusCode == HttpStatusCode.TooManyRequests || (int)response.StatusCode >= 500)
						{
							if (attempt >= maxAttempts)
								throw new InvalidOperationException(response.StatusCode == HttpStatusCode.TooManyRequests
									? "rate limit" : $"AI service error ({(int)response.StatusCode}).");
							var delay = TimeSpan.FromSeconds(Math.Pow(2, attempt));
							if (response.Headers.RetryAfter?.Delta is { } ra && ra < TimeSpan.FromSeconds(20)) delay = ra;
							_logger.LogWarning("OpenAI returned {Status}; retrying in {Delay}.", (int)response.StatusCode, delay);
							await Task.Delay(delay, ct);
							continue;
						}

						if (!response.IsSuccessStatusCode)
						{
							_logger.LogError("OpenAI error {Status}: {Body}", (int)response.StatusCode, body);
							throw new InvalidOperationException($"AI service error ({(int)response.StatusCode}).");
						}

						LogUsage(body);
						var text = ExtractOutputText(body);
						if (string.IsNullOrWhiteSpace(text))
						{
							if (attempt < maxAttempts) continue;
							throw new InvalidOperationException("The AI returned an empty response.");
						}

						text = text.Replace("```json", "").Replace("```", "").Trim();
						try
						{
							return JsonSerializer.Deserialize<RawCaptionSet>(text, JsonOptions);
						}
						catch (JsonException ex)
						{
							_logger.LogWarning(ex, "Could not parse AI JSON (attempt {Attempt}).", attempt);
							if (attempt >= maxAttempts) throw new InvalidOperationException("The AI returned an invalid response.");
						}
					}
				}
			}
			finally
			{
				_concurrency.Release();
			}
		}

		/// <summary>Logs the tokens a call used, so prompt changes can be measured.</summary>
		private void LogUsage(string body)
		{
			try
			{
				using var doc = JsonDocument.Parse(body);
				if (doc.RootElement.TryGetProperty("usage", out var u))
					_logger.LogInformation("Caption AI usage: input {Input} tokens, output {Output} tokens.",
						u.TryGetProperty("input_tokens", out var i) ? i.GetInt32() : -1,
						u.TryGetProperty("output_tokens", out var o) ? o.GetInt32() : -1);
			}
			catch (JsonException) { /* usage is informational only */ }
		}

		/// <summary>Reads the first output_text from a Responses API payload.</summary>
		private static string? ExtractOutputText(string body)
		{
			using var doc = JsonDocument.Parse(body);
			if (!doc.RootElement.TryGetProperty("output", out var output) || output.ValueKind != JsonValueKind.Array)
				return null;
			foreach (var item in output.EnumerateArray())
			{
				if (!item.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Array) continue;
				foreach (var part in content.EnumerateArray())
					if (part.TryGetProperty("text", out var t) && t.ValueKind == JsonValueKind.String)
						return t.GetString();
			}
			return null;
		}

		private string RequireApiKey()
		{
			var key = _configuration["OpenAI:ApiKey"];
			if (string.IsNullOrWhiteSpace(key))
				throw new InvalidOperationException("OpenAI API key not configured.");
			return key;
		}

		private static string FriendlyError(Exception ex) => ex switch
		{
			TimeoutException => "This platform took too long to generate. Please try again.",
			InvalidOperationException ioe when ioe.Message.Contains("rate limit") => "The AI service is busy right now. Please try again in a minute.",
			_ => "Captions for this platform could not be generated. Please try again."
		};

		// ================================================================ validation

		private sealed record CaptionOptions(string Topic, string ContentType, string Tone, string Language, string? TargetAudience, string CaptionLength);

		private static CaptionOptions Validate(string? topic, string? contentType, string? tone, string? language, string? audience, string? captionLength)
		{
			var t = OneLine(topic);
			if (string.IsNullOrWhiteSpace(t))
				throw new CaptionValidationException("Topic is required.");
			if (t.Length > MaxTopicLength)
				throw new CaptionValidationException($"Topic must be {MaxTopicLength} characters or fewer.");

			var a = OneLine(audience);
			if (a.Length > MaxAudienceLength)
				throw new CaptionValidationException($"Target audience must be {MaxAudienceLength} characters or fewer.");

			return new CaptionOptions(
				t,
				Pick(contentType, ContentTypes, "Post", "content type"),
				Pick(tone, Tones, "Informative", "tone"),
				Pick(language, Languages, "English", "language"),
				a.Length == 0 ? null : a,
				Pick(captionLength, PlatformGuidelines.CaptionLengths, "Medium", "caption length"));
		}

		private static string Pick(string? value, string[] allowed, string fallback, string label)
		{
			if (string.IsNullOrWhiteSpace(value)) return fallback;
			return allowed.FirstOrDefault(a => string.Equals(a, value.Trim(), StringComparison.OrdinalIgnoreCase))
				?? throw new CaptionValidationException($"Unsupported {label}: \"{value}\".");
		}

		/// <summary>Collapses whitespace and strips quotes so user text cannot break out of the prompt's quoted fields.</summary>
		private static string OneLine(string? s) =>
			Regex.Replace((s ?? string.Empty).Replace("\"", "'"), @"\s+", " ").Trim();

		private static string? Clip(string? s, int max)
		{
			if (string.IsNullOrWhiteSpace(s)) return null;
			s = s.Replace("\"", "'").Trim();
			return s.Length <= max ? s : s[..max];
		}
	}
}
