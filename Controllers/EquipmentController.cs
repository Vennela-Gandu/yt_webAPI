using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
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
	public async Task<IActionResult> List(int page = 1, int pageSize = 50, string search = null, int? categoryId = null, bool publishedOnly = false)
	{
		return Ok(await _repo.GetListAsync(page, pageSize, search, categoryId, publishedOnly));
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
		int id = await _repo.AddAsync(equipment);
		return Ok(new { equipmentID = id });
	}

	[HttpPut("edit")]
	public async Task<IActionResult> Edit(EquipmentModel equipment)
	{
		await _repo.UpdateAsync(equipment);
		return Ok();
	}

	[HttpDelete("{id}")]
	public async Task<IActionResult> Delete(int id)
	{
		await _repo.DeleteAsync(id);
		return Ok();
	}
}
