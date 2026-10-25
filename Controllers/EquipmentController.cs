using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using YouTubeCreator.Models;

[ApiController]
[Route("api/equipment")]
public class EquipmentController : ControllerBase
{
	private readonly EquipmentRepository _repo;
	private readonly ReactionRepository _reactions;

	public EquipmentController(EquipmentRepository repo, ReactionRepository reactions)
	{
		_repo = repo;
		_reactions = reactions;
	}

	[HttpGet("categories")]
	public async Task<IActionResult> Categories()
	{
		return Ok(await _repo.GetCategoriesAsync());
	}

	[HttpGet("list")]
	public async Task<IActionResult> List(int page = 1, int pageSize = 50, string search = null, int? categoryId = null, bool publishedOnly = false, string author = null)
	{
		return Ok(await _repo.GetListAsync(page, pageSize, search, categoryId, publishedOnly, author));
	}

	[HttpGet("{id}")]
	public async Task<IActionResult> ById(int id)
	{
		EquipmentModel equipment = await _repo.GetByIdAsync(id);
		if (equipment == null)
		{
			return NotFound();
		}
		return Ok(equipment);
	}
	[HttpPost("add")]
	public async Task<IActionResult> Add(EquipmentModel equipment)
	{
		string ratingError = RatingError(equipment.Rating);
		if (ratingError != null)
		{
			return BadRequest(new { error = ratingError });
		}

		try
		{
			int id = await _repo.AddAsync(equipment);
			return Ok(new { equipmentID = id });
		}
		catch (SqlException ex)
		{
			// The procedure raises a readable message for a duplicate title.
			return BadRequest(new { error = ex.Message });
		}
	}

	[HttpPut("edit")]
	public async Task<IActionResult> Edit(EquipmentModel equipment)
	{
		string ratingError = RatingError(equipment.Rating);
		if (ratingError != null)
		{
			return BadRequest(new { error = ratingError });
		}

		try
		{
			await _repo.UpdateAsync(equipment);
			return Ok();
		}
		catch (SqlException ex)
		{
			return BadRequest(new { error = ex.Message });
		}
	}

	/// <summary>
	/// A rating is optional; when given it must be 1–5 in half steps, the
	/// same rule the Equipment.Rating column enforces. Checked here so the
	/// editor gets a readable message rather than the database's.
	/// </summary>
	private static string RatingError(decimal? rating)
	{
		if (rating == null)
		{
			return null;
		}
		if (rating < 1 || rating > 5 || rating * 2 != Math.Floor(rating.Value * 2))
		{
			return "The rating must be between 1 and 5, in steps of 0.5.";
		}
		return null;
	}

	/// <summary>Related guides for the detail page, newest and closest first.</summary>
	[HttpGet("related/{id:int}")]
	public async Task<IActionResult> Related(int id, int top = 5)
	{
		return Ok(await _repo.GetRelatedAsync(id, top));
	}


	// ---------------- REACTIONS ----------------
	//
	// Counts are shared: they are stored per visitor in the database, so
	// every viewer sees the same totals. See Data/Sql/Reactions.sql.

	[HttpGet("{id}/reactions")]
	public async Task<IActionResult> GetReactions(int id)
	{
		return Ok(await _reactions.GetAsync("equipment", id));
	}

	[HttpPost("{id}/reaction")]
	public async Task<IActionResult> SetReaction(int id, [FromBody] ReactionRequest request)
	{
		string type = request?.Type?.Trim().ToLowerInvariant();

		// Anything else is a bad request rather than a silent no-op, so a
		// caller sending the wrong value finds out.
		if (type != null && type != "like" && type != "dislike")
		{
			return BadRequest(new { error = "type must be 'like', 'dislike', or omitted to withdraw a vote." });
		}

		// Empty means "withdraw", which the procedure represents as NULL.
		if (type == "") type = null;

		string visitor = VisitorKey.For(Request);

		// The procedure returns the new totals, so the guide page can update
		// without a second request.
		return Ok(await _reactions.SetAsync("equipment", id, visitor, type));
	}

	[HttpDelete("{id}")]
	public async Task<IActionResult> Delete(int id)
	{
		await _repo.DeleteAsync(id);
		return Ok();
	}
}
