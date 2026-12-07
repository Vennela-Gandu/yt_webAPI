using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using YouTubeCreator.Models;
using YouTubeCreator.Services.ContentResearch;

namespace YouTubeCreator.Controllers
{
	/// <summary>The five Content Ideas research tools.</summary>
	[ApiController]
	[Route("api/contentideas")]
	public class ContentIdeasController : ControllerBase
	{
		private readonly IContentResearchService _service;
		private readonly ILogger<ContentIdeasController> _log;

		public ContentIdeasController(IContentResearchService service, ILogger<ContentIdeasController> log)
		{
			_service = service;
			_log = log;
		}

		/// <summary>Runs one tool's research and returns verified suggestions.</summary>
		[HttpPost("research")]
		[EnableRateLimiting("content-research")]
		public async Task<IActionResult> Research([FromBody] ContentResearchRequest request, CancellationToken ct)
		{
			if (request == null)
				return BadRequest(new { success = false, message = "Please fill in the form." });

			try
			{
				var data = await _service.ResearchAsync(request, ct);
				return Ok(new { success = true, data });
			}
			catch (ContentResearchValidationException ex)
			{
				return BadRequest(new { success = false, message = ex.Message, field = ex.Field });
			}
			catch (ContentResearchBusyException ex)
			{
				return StatusCode(429, new { success = false, message = ex.Message });
			}
			catch (TimeoutException)
			{
				return StatusCode(504, new { success = false, message = "The research took too long to finish. Please try again." });
			}
			catch (OperationCanceledException) when (ct.IsCancellationRequested)
			{
				return StatusCode(499);
			}
			catch (Exception ex)
			{
				_log.LogError(ex, "Content research failed for tool {Tool}", request.Tool);
				return StatusCode(500, new { success = false, message = "The research could not be completed right now. Please try again shortly." });
			}
		}
	}
}
