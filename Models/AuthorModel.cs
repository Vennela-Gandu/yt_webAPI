namespace YouTubeCreator.Models
{
	/// <summary>
	/// A person who writes posts or equipment guides. Posts and equipment
	/// reference an author by <see cref="Name"/>, and <see cref="Slug"/> is the
	/// public URL segment (/author/&lt;slug&gt;).
	/// </summary>
	public class AuthorModel
	{
		public int AuthorID { get; set; }
		public string Name { get; set; }
		public string? Slug { get; set; }
		public string? Role { get; set; }            // e.g. "YouTube Growth Strategist"
		public string? Experience { get; set; }      // e.g. "8+ years"
		public string? Bio { get; set; }             // the longer "relevant details" text
		public string? PhotoUrl { get; set; }
		public string? Email { get; set; }
		public string? YoutubeUrl { get; set; }
		public string? InstagramUrl { get; set; }
		public string? LinkedinUrl { get; set; }
		public string? XUrl { get; set; }
		public bool IsActive { get; set; } = true;
		public DateTime? CreatedDate { get; set; }
		public DateTime? UpdatedDate { get; set; }

		// Read-only, computed by sp_Author_All for the admin table and the
		// public author index.
		public int PostCount { get; set; }
		public int EquipmentCount { get; set; }
	}

	/// <summary>Just what the editors' author dropdowns need.</summary>
	public class AuthorNameDto
	{
		public int AuthorID { get; set; }
		public string Name { get; set; }
		public string? Slug { get; set; }
	}
}
