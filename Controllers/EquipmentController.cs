using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using YouTubeCreator.Models;

[ApiController]
[Route("api/equipment")]
public class EquipmentController : ControllerBase
{
	private readonly EquipmentRepository _repo;

	public EquipmentController(EquipmentRepository repo)
	{
		_repo = repo;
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

	/// <summary>Related guides for the detail page, newest and closest first.</summary>
	[HttpGet("related/{id:int}")]
	public async Task<IActionResult> Related(int id, int top = 5)
	{
		return Ok(await _repo.GetRelatedAsync(id, top));
	}

	[HttpDelete("{id}")]
	public async Task<IActionResult> Delete(int id)
	{
		await _repo.DeleteAsync(id);
		return Ok();
	}
}
