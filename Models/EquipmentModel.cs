namespace YouTubeCreator.Models
{
	public class EquipmentModel
	{
		public int EquipmentID { get; set; }
		public string Title { get; set; }
		public string ShortDescription { get; set; }
		public string Description { get; set; }
		public string? Keywords { get; set; }
		public DateTime? PublishedDate { get; set; }
		public DateTime? UpdatedDate { get; set; }   // set when an already-published item is edited
		public string? AuthorName { get; set; }
		// URL of the picture shown between the title and the body.
		public string? FeaturedImage { get; set; }
		// The reviewer's score, 1–5 in half steps; null while the guide is unrated.
		public decimal? Rating { get; set; }
		public string? Status { get; set; }              // Draft / Scheduled / Published (read-only, computed)
		public string? CategoryIDs { get; set; }         // CSV of selected main + sub ids (write)
		public List<EquipmentCategoryDto>? Categories { get; set; }  // attached categories (read)
		public int TotalCount { get; set; }
	}

	public class EquipmentCategoryDto
	{
		public int CategoryID { get; set; }
		public string Name { get; set; }
		public int? ParentCategoryID { get; set; }       // null => main category, else sub
	}

	/// <summary>One entry in the "related equipment" list under a guide.</summary>
	public class EquipmentRelatedDto
	{
		public int EquipmentID { get; set; }
		public string Title { get; set; }
		public string? ShortDescription { get; set; }
		public DateTime? PublishedDate { get; set; }
		public int SharedCategories { get; set; }
		/// <summary>Genuinely related (shared specific sub category or same brand) — may be shown as "Try this".</summary>
		public bool IsCloseMatch { get; set; }
	}

	public class PagedEquipmentResponse
	{
		public int TotalCount { get; set; }
		public List<EquipmentModel> Equipments { get; set; }
	}
}
