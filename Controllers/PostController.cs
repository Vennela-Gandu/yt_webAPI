// YouTubeCreator, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null
// PostController
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using YouTubeCreator.Models;

[ApiController]
[Route("api/post")]
public class PostController : ControllerBase
{
	// Must match MAX_IMAGE_BYTES in the web app's upload adapter.
	private const long MaxImageBytes = 5 * 1024 * 1024;

	private static readonly HashSet<string> AllowedImageExtensions =
		new HashSet<string>(StringComparer.OrdinalIgnoreCase)
		{
			".jpg", ".jpeg", ".png", ".gif", ".webp", ".svg"
		};

	private readonly PostRepository _repo;
	private readonly ReactionRepository _reactions;
	private readonly IWebHostEnvironment _env;

	public PostController(PostRepository repo, IWebHostEnvironment env, ReactionRepository reactions)
	{
		_repo = repo;
		_env = env;
		_reactions = reactions;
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

	/// <summary>
	/// The admin blog table. Includes scheduled posts, which the public list
	/// endpoint deliberately hides.
	/// </summary>
	[HttpGet("adminList")]
	public async Task<IActionResult> AdminList()
	{
		return Ok(await _repo.GetAdminListAsync());
	}

	[HttpDelete("{id:int}")]
	public async Task<IActionResult> Delete(int id)
	{
		bool deleted = await _repo.DeleteAsync(id);
		if (!deleted)
		{
			return NotFound(new { error = "That post no longer exists." });
		}
		return Ok();
	}

	[HttpGet("category")]
	public async Task<IActionResult> ByCategory(int page = 1, int pageSize = 10, string search = null, int? categoryId = null, string author = null)
	{
		return Ok(await _repo.GetByCategoryAsync(page, pageSize, search, categoryId, author));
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


	// ---------------- REACTIONS ----------------
	//
	// Counts are shared: they are stored per visitor in the database, so
	// every viewer sees the same totals. See Data/Sql/Reactions.sql.

	[HttpGet("{id}/reactions")]
	public async Task<IActionResult> GetReactions(int id)
	{
		return Ok(await _reactions.GetAsync("post", id));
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

		// The procedure returns the new totals, so the article page can update
		// without a second request.
		return Ok(await _reactions.SetAsync("post", id, visitor, type));
	}

	[HttpGet("getAllCategories")]
	public async Task<IActionResult> GetAllCategories(string type)
	{
		return Ok(await _repo.GetAllAsync(type));
	}

	// The CKEditor upload adapter in both the blog and the equipment editor
	// POSTs the chosen image here and expects { url } back, so the saved
	// content references a file instead of embedding base64.
	[HttpPost("uploadImage")]
	[RequestSizeLimit(MaxImageBytes + 1024)]
	public async Task<IActionResult> UploadImage(IFormFile file)
	{
		if (file == null || file.Length == 0)
		{
			return BadRequest(new { error = "No image was received." });
		}

		if (file.Length > MaxImageBytes)
		{
			return BadRequest(new { error = "Image must be 5 MB or smaller." });
		}

		string extension = Path.GetExtension(file.FileName)?.ToLowerInvariant();
		if (string.IsNullOrEmpty(extension) || !AllowedImageExtensions.Contains(extension))
		{
			return BadRequest(new { error = "Only JPG, PNG, GIF, WEBP and SVG images are allowed." });
		}

		// Never trust the client's file name — build our own.
		string fileName = Guid.NewGuid().ToString("N") + extension;
		string uploadRoot = Path.Combine(_env.WebRootPath ?? "wwwroot", "uploads");
		Directory.CreateDirectory(uploadRoot);

		string fullPath = Path.Combine(uploadRoot, fileName);
		using (FileStream stream = new FileStream(fullPath, FileMode.Create))
		{
			await file.CopyToAsync(stream);
		}

		// Absolute URL: the editor content is served from the web app, which is
		// a different origin than this API, so a relative path would not resolve.
		string url = $"{Request.Scheme}://{Request.Host}/uploads/{fileName}";
		return Ok(new { url });
	}

	/// <summary>
	/// One post. publishedOnly is for the public article page: a scheduled post
	/// is then answered as not found until its time, the same rule the public
	/// list applies. The admin editor leaves it off, since it has to open a
	/// post before it goes live.
	/// </summary>
	[HttpGet("{id:int}")]
	public async Task<IActionResult> ById(int id, bool publishedOnly = false)
	{
		PostModel post = await _repo.GetById(id);
		if (post == null)
		{
			return NotFound();
		}

		// PublishedDate is stored in UTC (see Data/Sql/BlogAuthoring.sql).
		if (publishedOnly && post.PublishedDate > DateTime.UtcNow)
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
