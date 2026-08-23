using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using YouTubeCreator.Models;

[ApiController]
[Route("api/author")]
public class AuthorController : ControllerBase
{
	private readonly AuthorRepository _repo;

	public AuthorController(AuthorRepository repo)
	{
		_repo = repo;
	}

	/// <summary>Admin table and the public /author index.</summary>
	[HttpGet("list")]
	public async Task<IActionResult> List(bool activeOnly = false)
	{
		return Ok(await _repo.GetAllAsync(activeOnly));
	}

	/// <summary>Names for the post and equipment editors' dropdowns.</summary>
	[HttpGet("names")]
	public async Task<IActionResult> Names()
	{
		return Ok(await _repo.GetNamesAsync());
	}

	[HttpGet("{id:int}")]
	public async Task<IActionResult> ById(int id)
	{
		AuthorModel author = await _repo.GetByIdAsync(id);
		if (author == null)
		{
			return NotFound();
		}
		return Ok(author);
	}

	/// <summary>The public author page resolves by slug, not id.</summary>
	[HttpGet("slug/{slug}")]
	public async Task<IActionResult> BySlug(string slug)
	{
		AuthorModel author = await _repo.GetBySlugAsync(slug);
		if (author == null)
		{
			return NotFound();
		}
		return Ok(author);
	}

	[HttpPost("add")]
	public async Task<IActionResult> Add(AuthorModel author)
	{
		if (!TryValidate(author, out string error))
		{
			return BadRequest(new { error });
		}

		try
		{
			return Ok(new { authorID = await _repo.AddAsync(author) });
		}
		catch (SqlException ex)
		{
			// The procedure raises a readable message for a duplicate name.
			return BadRequest(new { error = ex.Message });
		}
	}

	[HttpPut("edit")]
	public async Task<IActionResult> Edit(AuthorModel author)
	{
		if (!TryValidate(author, out string error))
		{
			return BadRequest(new { error });
		}

		try
		{
			await _repo.UpdateAsync(author);
			return Ok();
		}
		catch (SqlException ex)
		{
			return BadRequest(new { error = ex.Message });
		}
	}

	[HttpDelete("{id:int}")]
	public async Task<IActionResult> Delete(int id)
	{
		try
		{
			await _repo.DeleteAsync(id);
			return Ok();
		}
		catch (SqlException ex)
		{
			// Raised when the author still has posts or equipment credited.
			return BadRequest(new { error = ex.Message });
		}
	}

	private static bool TryValidate(AuthorModel author, out string error)
	{
		if (author == null || string.IsNullOrWhiteSpace(author.Name))
		{
			error = "Author name is required.";
			return false;
		}

		if (string.IsNullOrWhiteSpace(author.Slug))
		{
			error = "Author slug is required.";
			return false;
		}

		error = null;
		return true;
	}
}
