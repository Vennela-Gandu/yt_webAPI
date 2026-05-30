using System;
using System.Buffers.Text;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using YouTubeCreator.Models;
using static Microsoft.Extensions.Logging.EventSource.LoggingEventSource;

namespace YouTubeCreator.Services
{
    public class ContentGenerationService : IContentGenerationService
    {
        private readonly IConfiguration _configuration;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<ContentGenerationService> _logger;
		private static readonly SemaphoreSlim _openAiSemaphore = new(1, 1);


		public ContentGenerationService(
            IConfiguration configuration,
            IHttpClientFactory httpClientFactory,
            ILogger<ContentGenerationService> logger)
        {
            _configuration = configuration;
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

		public async Task<ContentResponse> GenerateContentAsync(ContentRequest request)
		{
			var apiKey = _configuration["OpenAI:ApiKey"];
			if (string.IsNullOrWhiteSpace(apiKey))
				throw new InvalidOperationException("OpenAI API key not configured.");

			var prompt = BuildPrompt(request);
			var maxRetries = 5;

			var httpClient = _httpClientFactory.CreateClient();
			httpClient.DefaultRequestHeaders.Authorization =
				new AuthenticationHeaderValue("Bearer", apiKey);

			await _openAiSemaphore.WaitAsync(); // 🔒 Global throttle
			try
			{
				for (int attempt = 0; attempt < maxRetries; attempt++)
				{
					try
					{
						var body = new
						{
							model = "gpt-4.1-mini",
							input = new object[]
							{
						new
						{
							role = "system",
							content = "You are a YouTube content strategist expert. Return ONLY valid JSON. No markdown, no code blocks."
						},
						new
						{
							role = "user",
							content = prompt
						}
							},
							max_output_tokens = 2000,
							temperature = 0.7
						};

						var json = JsonSerializer.Serialize(body);
						var content = new StringContent(json, Encoding.UTF8, "application/json");

						var response = await httpClient.PostAsync(
							"https://api.openai.com/v1/responses",
							content
						);

						// 🔁 429 handling
						if (response.StatusCode == HttpStatusCode.TooManyRequests)
						{
							int delayMs = (int)Math.Pow(2, attempt) * 1000;

							if (response.Headers.TryGetValues("Retry-After", out var values) &&
								int.TryParse(values.FirstOrDefault(), out var retryAfter))
							{
								delayMs = retryAfter * 1000;
							}

							_logger.LogWarning($"429 Too Many Requests. Retrying in {delayMs} ms...");
							await Task.Delay(delayMs);
							continue;
						}

						var responseText = await response.Content.ReadAsStringAsync();

						if (!response.IsSuccessStatusCode)
						{
							_logger.LogError($"OpenAI API Error: {responseText}");
							throw new InvalidOperationException(responseText);
						}

						// 🔹 Parse Responses API output
						using var doc = JsonDocument.Parse(responseText);
						var outputText = doc
							.RootElement
							.GetProperty("output")[0]
							.GetProperty("content")[0]
							.GetProperty("text")
							.GetString();

						if (string.IsNullOrWhiteSpace(outputText))
							throw new InvalidOperationException("AI returned empty output.");

						// 🔹 Clean accidental code fences (safety)
						outputText = outputText
							.Replace("```json", "")
							.Replace("```", "")
							.Trim();

						var parsed = JsonSerializer.Deserialize<ContentResponse>(
							outputText,
							new JsonSerializerOptions
							{
								PropertyNameCaseInsensitive = true
							});

						return parsed ?? new ContentResponse();
					}
					catch (Exception ex) when (attempt < maxRetries - 1)
					{
						int delayMs = (int)Math.Pow(2, attempt) * 1000;
						_logger.LogWarning(ex, $"Attempt {attempt + 1} failed. Retrying in {delayMs} ms...");
						await Task.Delay(delayMs);
					}
				}

				throw new InvalidOperationException("Failed to generate content after multiple retries.");
			}
			finally
			{
				_openAiSemaphore.Release(); // 🔓 Release throttle
			}
		}

		private object ResponseObject(ContentRequest request)
        {
            if (request.generateArea == "ytseo")
            {
                return new
                {
                    titles = new[]
                {
                        "title1",
                        "title2",
                        "title3",
                        "title4",
                        "title5"
                        },
                    description = "full description here",
                    keywords = new[]
                {
                        "keyword1",
                        "keyword2"
                        },
                    hashtags = new[]
                {
                        "#hashtag1",
                        "#hashtag2"
                        },
                    captions = new[]
                {
                        "caption1",
                        "caption2"
                        },
                    faqs = new[]
                {
                        "question1","question2"
                        //new
                        //{
                        //question = "Q1",
                        //answer = "A1"
                        //},
                        //new
                        //{
                        //question = "Q2",
                        //answer = "A2"
                        //}
                        }
                };
                
				

			}
			else if (request.generateArea == "music") {

				return new
                {
                    trendingMusic = new[]
                {
                        new
                        {
                            title = "t1",
                            artist = "A1",
                            url = "u1"
                        },
                        new
                        {
                            title = "t2",
                            artist = "A2",
                            url = "u2"
                        }
                        }
                };
				

			}
            else
            {
                return new { };
            }
		}
        private string BuildPrompt(ContentRequest request)
        {
            var details = BuildCategoryDetails(request);
            var audienceType = GetAudienceType(request.Category);

            var resobj = ResponseObject(request);


				return $@"Generate YouTube content for a {request.Category} video.

Topic: {request.Topic}
{details}

Provide the following in JSON format:
1. Generate 3 YouTube titles (≤70 chars) using main keywords and curiosity hooks.
2. Write an 1000–1500 char YouTube description with the primary keyword in the first 120 chars.
3. Generate 18–22 lowercase SEO keywords (350–400 chars),
long-tail {audienceType}, and intent-based terms. No hashtags.
4. Generate 5 lowercase YouTube hashtags. Output hashtags only.
5. Generate 5 SEO-focused FAQs (questions only).
6. Generate 3 social captions with strong hooks, keywords, and CTAs.
returning ONLY valid JSON in the exact structure: {resobj}.

Do not include any markdown, code blocks, or explanations. Return only the JSON object.";
		}
        //7. Suggest 5 trending YouTube/Instagram tracks for India in 2026 based on topic and category, 
        private string BuildCategoryDetails(ContentRequest request)
        {
            var details = new List<string>();

            // Common
            if (!string.IsNullOrEmpty(request.Language)) details.Add($"Language: {request.Language}");
            if (!string.IsNullOrEmpty(request.ContentType)) details.Add($"Content Type: {request.ContentType}");
            if (!string.IsNullOrEmpty(request.Location)) details.Add($"Location: {request.Location}");
            if (!string.IsNullOrEmpty(request.TargetAudience)) details.Add($"Target Audience: {request.TargetAudience}");

            // Education
            if (!string.IsNullOrEmpty(request.TargetGrade)) details.Add($"Target Grade/Class: {request.TargetGrade}");
            if (!string.IsNullOrEmpty(request.TargetExam)) details.Add($"Target Exam: {request.TargetExam}");

            // Autos & Vehicles
            if (!string.IsNullOrEmpty(request.VehicleType)) details.Add($"Vehicle Type: {request.VehicleType}");
            if (!string.IsNullOrEmpty(request.ModelName)) details.Add($"Model: {request.ModelName}");

            // Comedy
            if (!string.IsNullOrEmpty(request.ComedyType)) details.Add($"Comedy Type: {request.ComedyType}");
            if (!string.IsNullOrEmpty(request.ComedianName)) details.Add($"Comedian: {request.ComedianName}");

            // Entertainment
            if (!string.IsNullOrEmpty(request.ActorName)) details.Add($"Actor: {request.ActorName}");
            if (!string.IsNullOrEmpty(request.MovieName)) details.Add($"Movie/Series: {request.MovieName}");

            // Film & Animation
            if (!string.IsNullOrEmpty(request.FilmStyle)) details.Add($"Style: {request.FilmStyle}");
            if (!string.IsNullOrEmpty(request.StoryTheme)) details.Add($"Theme: {request.StoryTheme}");

            // Gaming
            if (!string.IsNullOrEmpty(request.GameTitle)) details.Add($"Game: {request.GameTitle}");
            if (!string.IsNullOrEmpty(request.SkillLevel)) details.Add($"Skill Level: {request.SkillLevel}");
            if (!string.IsNullOrEmpty(request.Platform)) details.Add($"Platform: {request.Platform}");

            // Howto & Style
            if (!string.IsNullOrEmpty(request.Materials)) details.Add($"Materials/Tools: {request.Materials}");

            // Music
            if (!string.IsNullOrEmpty(request.SongName)) details.Add($"Song: {request.SongName}");
            if (!string.IsNullOrEmpty(request.ArtistName)) details.Add($"Artist: {request.ArtistName}");

            // News & Politics
            if (!string.IsNullOrEmpty(request.Timeframe)) details.Add($"Timeframe: {request.Timeframe}");

            // Nonprofits & Activism
            if (!string.IsNullOrEmpty(request.CauseName)) details.Add($"Cause: {request.CauseName}");
            if (!string.IsNullOrEmpty(request.EventName)) details.Add($"Event: {request.EventName}");

            // People & Blogs
            if (!string.IsNullOrEmpty(request.VlogType)) details.Add($"Vlog Type: {request.VlogType}");
            if (!string.IsNullOrEmpty(request.PersonName)) details.Add($"Person: {request.PersonName}");

            // Pets & Animals
            if (!string.IsNullOrEmpty(request.AnimalType)) details.Add($"Animal Type: {request.AnimalType}");
            if (!string.IsNullOrEmpty(request.PetName)) details.Add($"Pet Name: {request.PetName}");

            // Science & Technology
            if (!string.IsNullOrEmpty(request.BrandName)) details.Add($"Brand/Device: {request.BrandName}");

            // Sports
            if (!string.IsNullOrEmpty(request.SportType)) details.Add($"Sport: {request.SportType}");
            if (!string.IsNullOrEmpty(request.PlayerName)) details.Add($"Player/Team: {request.PlayerName}");
            if (!string.IsNullOrEmpty(request.TournamentName)) details.Add($"Tournament: {request.TournamentName}");

            // Travel & Events
            if (!string.IsNullOrEmpty(request.DestinationName)) details.Add($"Destination: {request.DestinationName}");
            if (!string.IsNullOrEmpty(request.TravelType)) details.Add($"Travel Type: {request.TravelType}");
            if (!string.IsNullOrEmpty(request.Duration)) details.Add($"Duration: {request.Duration}");

            return details.Count > 0 ? string.Join("\n", details) : "";
        }

        private string GetAudienceType(string category)
        {
            return category switch
            {
                "Education" => "students",
                "Gaming" => "gamers",
                "Music" => "music lovers",
                "Sports" => "sports fans",
                "Science & Technology" => "tech enthusiasts",
                "Pets & Animals" => "pet owners",
                "Travel & Events" => "travelers",
                "Autos & Vehicles" => "car enthusiasts",
                _ => "viewers"
            };
        }

		public class SeoContentResponse
		{
			public List<string> Titles { get; set; }
			public string Description { get; set; }
			public List<string> Keywords { get; set; }
			public List<string> Hashtags { get; set; }
		}

		public class EngagementContentResponse
		{
			public List<string> Faqs { get; set; }
			public List<string> Captions { get; set; }
			public List<string> Tracks { get; set; }
		}

		public async Task<ContentResponse> GenerateContentAsync(ContentRequest request,string newone)
		{
			var seo = await CallOpenAiAsync<SeoContentResponse>(
				BuildSeoPrompt(request),
				600
			);

			var engagement = await CallOpenAiAsync<EngagementContentResponse>(
				BuildEngagementPrompt(request),
				600
			);

			return new ContentResponse
			{
				Titles = seo.Titles,
				Description = seo.Description,
				Keywords = seo.Keywords,
				Hashtags = seo.Hashtags,
				Faqs = engagement.Faqs,
				Captions = engagement.Captions,
				//Tracks = engagement.Tracks
			};
		}


		private async Task<T> CallOpenAiAsync<T>(string prompt, int maxTokens)
		{
			var apiKey = _configuration["OpenAI:ApiKey"];
			var client = _httpClientFactory.CreateClient();

			client.DefaultRequestHeaders.Authorization =
				new AuthenticationHeaderValue("Bearer", apiKey);

			await _openAiSemaphore.WaitAsync();
			try
			{
				var body = new
				{
                    model = "gpt-4.1-mini",
                    input = prompt,
                    max_output_tokens = maxTokens,
                    temperature = 0.7

                    //model= "gpt-4o-mini",
                    //                input= "Return JSON: { \"ok\": true }",
                    //                max_output_tokens= 30
                };

				var json = JsonSerializer.Serialize(body);
				var content = new StringContent(json, Encoding.UTF8, "application/json");

				var response = await client.PostAsync(
					"https://api.openai.com/v1/responses",
					content
				);

				if (response.StatusCode == HttpStatusCode.TooManyRequests)
					throw new Exception("OpenAI rate limit hit (429)");

				var responseText = await response.Content.ReadAsStringAsync();

				if (!response.IsSuccessStatusCode)
					throw new Exception(responseText);

				using var doc = JsonDocument.Parse(responseText);
				var text = doc.RootElement
					.GetProperty("output")[0]
					.GetProperty("content")[0]
					.GetProperty("text")
					.GetString();

				text = text.Replace("```json", "").Replace("```", "").Trim();

				return JsonSerializer.Deserialize<T>(
					text,
					new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
				);
			}
			finally
			{
				_openAiSemaphore.Release();
			}
		}

		private string BuildSeoPrompt(ContentRequest request)
		{
			return $@"
YouTube SEO content for a {request.Category} video.

                Topic: {request.Topic}

                Return ONLY valid JSON with:
                - titles: 5 high-CTR YouTube titles under 95 characters
                - description: 900–1100 character SEO-optimized description
                - keywords: 30–35 lowercase keywords
                - hashtags: 5–7 lowercase hashtags with #

                No markdown. JSON only.";
		}
		private string BuildEngagementPrompt(ContentRequest request)
		{
			return $@"Generate engagement content for a {request.Category} YouTube video.

            Topic: {request.Topic}

            Return ONLY valid JSON with:
            - faqs: 5 FAQs with detailed answers
            - captions: 3 social media captions with hooks and CTAs
            - tracks: 5 trending YouTube/Instagram tracks for India (2026)

            No markdown. JSON only.";
		            }
	


	// Chat Completions API Response Models
	private class ChatCompletionResponse
        {
            [JsonPropertyName("id")]
            public string? Id { get; set; }

            [JsonPropertyName("object")]
            public string? Object { get; set; }

            [JsonPropertyName("created")]
            public long Created { get; set; }

            [JsonPropertyName("model")]
            public string? Model { get; set; }

            [JsonPropertyName("choices")]
            public List<Choice>? Choices { get; set; }

            [JsonPropertyName("usage")]
            public Usage? Usage { get; set; }
        }

        private class Choice
        {
            [JsonPropertyName("index")]
            public int Index { get; set; }

            [JsonPropertyName("message")]
            public ChatMessage? Message { get; set; }

            [JsonPropertyName("finish_reason")]
            public string? FinishReason { get; set; }
        }

        private class ChatMessage
        {
            [JsonPropertyName("role")]
            public string? Role { get; set; }

            [JsonPropertyName("content")]
            public string? Content { get; set; }
        }

        private class Usage
        {
            [JsonPropertyName("prompt_tokens")]
            public int PromptTokens { get; set; }

            [JsonPropertyName("completion_tokens")]
            public int CompletionTokens { get; set; }

            [JsonPropertyName("total_tokens")]
            public int TotalTokens { get; set; }
        }
    }
}
