// YouTubeCreator, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null
// PostController
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using YouTubeCreator.Models;

[ApiController]
[Route("api/post")]
public class PostController : ControllerBase
{
	private readonly PostRepository _repo;

	public PostController(PostRepository repo)
	{
		_repo = repo;
	}

	[HttpPost("add")]
	public async Task<IActionResult> Add(PostModel post)
	{
		await _repo.AddAsync(post);
		return Ok();
	}

	[HttpPut("edit")]
	public async Task<IActionResult> Edit(PostModel post)
	{
		await _repo.UpdateAsync(post);
		return Ok();
	}

	[HttpGet("category")]
	public async Task<IActionResult> ByCategory(int page = 1, int pageSize = 10, string search = null, int? categoryId = null)
	{
		return Ok(await _repo.GetByCategoryAsync(page, pageSize, search, categoryId));
	}

	[HttpGet("trending")]
	public async Task<IActionResult> Trending(int page = 1, int pageSize = 10, string search = null)
	{
		return Ok(await _repo.GetTrendingAsync(page, pageSize, search));
	}

	[HttpPost("{id}/view")]
	public async Task<IActionResult> RecordView(int id)
	{
		await _repo.RecordViewAsync(id);
		return Ok();
	}

	[HttpGet("getAllCategories")]
	public async Task<IActionResult> GetAllCategories(string type)
	{
		return Ok(await _repo.GetAllAsync(type));
	}

	[HttpGet("{id}")]
	public async Task<IActionResult> ById(int id)
	{
		PostModel post = await _repo.GetById(id);
		if (post == null)
		{
			return NotFound();
		}
		return Ok(post);
	}

	[HttpGet("getAllFAQs")]
	public async Task<IActionResult> GetAllFAQs(int page = 1, int pageSize = 10, string search = null, int? categoryId = null)
	{
		return Ok(await _repo.GetAllFAQs(page, pageSize, search, categoryId));
	}

	[HttpGet("getFAQById/{id}")]
	public async Task<FAQModel> GetFAQById(int id)
	{
		return await _repo.GetFAQById(id);
	}

	[HttpPost("addFAQ")]
	public async Task<IActionResult> AddFAQ(FAQModel model)
	{
		await _repo.AddFAQ(model);
		return Ok();
	}

	[HttpPut("updateFAQ/{id}")]
	public async Task<IActionResult> UpdateFAQ(int id, FAQModel model)
	{
		model.FAQID = id;
		await _repo.UpdateFAQ(model);
		return Ok();
	}

	[HttpGet("related/{postId}")]
	public async Task<IActionResult> GetRelatedPosts(int postId)
	{
		return Ok(await _repo.GetRelatedPosts(postId));
	}
}
