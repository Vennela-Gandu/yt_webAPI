using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using YouTubeCreator.Models;
using YouTubeCreator.Services;

namespace YouTubeCreator.Controllers
{
	/// <summary>
	/// Multi-platform Caption &amp; Hashtag Generator.
	/// POST api/captions/generate   — captions for every selected platform.
	/// POST api/captions/regenerate — one replacement caption, rescored.
	/// GET  api/captions/options    — the platforms and choices the generator accepts.
	/// </summary>
	[ApiController]
	[Route("api/captions")]
	public class CaptionController : ControllerBase
	{
		public const string GeneratePolicy = "captions-generate";
		public const string RegeneratePolicy = "captions-regenerate";

		private readonly ICaptionGenerationService _captions;
		private readonly ILogger<CaptionController> _logger;

		public CaptionController(ICaptionGenerationService captions, ILogger<CaptionController> logger)
		{
			_captions = captions;
			_logger = logger;
		}

		[HttpGet("options")]
		public IActionResult Options() => Ok(new
		{
			platforms = PlatformGuidelines.Platforms,
			variationTypes = PlatformGuidelines.VariationTypes,
			generationVariations = PlatformGuidelines.GenerationVariations,
			maxCaptionsPerPlatform = PlatformGuidelines.MaxCaptionsPerPlatform,
			exclusivePlatform = PlatformGuidelines.GeneralPlatform,
			contentTypes = CaptionGenerationService.ContentTypes,
			tones = CaptionGenerationService.Tones,
			languages = CaptionGenerationService.Languages,
			captionLengths = PlatformGuidelines.CaptionLengths,
			guidelineVersion = PlatformGuidelines.Version
		});

		[HttpPost("generate")]
		[EnableRateLimiting(GeneratePolicy)]
		public Task<IActionResult> Generate([FromBody] CaptionGenerateRequest request, CancellationToken ct) =>
			Run(async () =>
			{
				var result = await _captions.GenerateAsync(request, ct);
				return Ok(new { success = result.Platforms.Any(p => p.Success), data = result });
			});

		[HttpPost("regenerate")]
		[EnableRateLimiting(RegeneratePolicy)]
		public Task<IActionResult> Regenerate([FromBody] CaptionRegenerateRequest request, CancellationToken ct) =>
			Run(async () =>
			{
				var result = await _captions.RegenerateAsync(request, ct);
				return Ok(new { success = true, data = result });
			});

		private async Task<IActionResult> Run(Func<Task<IActionResult>> action)
		{
			try
			{
				return await action();
			}
			catch (CaptionValidationException ex)
			{
				return BadRequest(new { success = false, error = "Invalid request", message = ex.Message });
			}
			catch (OperationCanceledException) when (HttpContext.RequestAborted.IsCancellationRequested)
			{
				return StatusCode(499);
			}
			catch (TimeoutException ex)
			{
				_logger.LogWarning(ex, "Caption request timed out");
				return StatusCode(504, new { success = false, error = "Timeout", message = "The AI service took too long. Please try again." });
			}
			catch (InvalidOperationException ex) when (ex.Message.Contains("rate limit"))
			{
				_logger.LogWarning(ex, "OpenAI rate limit");
				return StatusCode(429, new { success = false, error = "Busy", message = "The AI service is busy. Please try again in a minute." });
			}
			catch (Exception ex)
			{
				// Never echo internal details (they may include upstream responses) to the client.
				_logger.LogError(ex, "Caption request failed");
				return StatusCode(500, new { success = false, error = "Failed", message = "Captions could not be generated. Please try again." });
			}
		}
	}
}
