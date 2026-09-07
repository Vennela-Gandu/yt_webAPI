// YouTubeCreator, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null
// YouTubeCreator.Models.ReactionModels
namespace YouTubeCreator.Models
{
	/// <summary>The like and dislike totals for one article.</summary>
	public class ReactionCounts
	{
		public int Likes { get; set; }
		public int Dislikes { get; set; }
	}

	/// <summary>The body of a reaction request.</summary>
	public class ReactionRequest
	{
		/// <summary>"like", "dislike", or null/empty to withdraw a vote.</summary>
		public string Type { get; set; }
	}
}
