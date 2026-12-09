using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;

/// <summary>
/// Read by the web server (yt_webUI src/server.ts), which keeps a copy for a
/// few minutes and answers retired and malformed URLs with 301 or 410.
/// </summary>
[ApiController]
[Route("api/redirects")]
public class RedirectController : ControllerBase
{
	private readonly RedirectRepository _repo;

	public RedirectController(RedirectRepository repo)
	{
		_repo = repo;
	}

	[HttpGet]
	public async Task<IActionResult> Get()
	{
		return Ok(await _repo.GetTableAsync());
	}
}
