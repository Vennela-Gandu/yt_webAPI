using System.Text.Json.Serialization;

namespace YouTubeCreator.Models
{
    public class ContentResponse
    {
        [JsonPropertyName("titles")]
        public List<string>? Titles { get; set; } = new List<string>();

        [JsonPropertyName("description")]
        public string Description { get; set; } = string.Empty;

        [JsonPropertyName("keywords")]
        public List<string>? Keywords { get; set; } = new List<string>();

        [JsonPropertyName("hashtags")]
        public List<string>? Hashtags { get; set; } = new List<string>();

		[JsonPropertyName("captions")]
		public List<string>? Captions { get; set; } = new List<string>();

		[JsonPropertyName("faqs")]
        public List<string>? Faqs { get; set; } = new List<string>();
		//[JsonPropertyName("trendingMusic")]
		//public List<TrendingMusic>? TrendingMusic { get; set; } = new List<TrendingMusic>();
		//[JsonPropertyName("tracks")]
		//public List<string>? Tracks { get; set; } = new List<string>();
	}
    public class TrendingMusic
    {
	public string? title { get; set; }
		public string? artist { get; set; }
		public string? url { get; set; }
	}
}
