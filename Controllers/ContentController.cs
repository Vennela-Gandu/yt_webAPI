using Microsoft.AspNetCore.Mvc;
using YouTubeCreator.Models;
using YouTubeCreator.Services;

namespace YouTubeCreator.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ContentController : ControllerBase
    {
        private readonly IContentGenerationService _contentService;
        private readonly ILogger<ContentController> _logger;

        public ContentController(
            IContentGenerationService contentService,
            ILogger<ContentController> logger)
        {
            _contentService = contentService;
            _logger = logger;
        }

        [HttpPost("generate")]
        public async Task<IActionResult> GenerateContent([FromBody] ContentRequest request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(request.Topic))
                {
                    return BadRequest(new { error = "Topic is required" });
                }

                var result = await _contentService.GenerateContentAsync(request);
                return Ok(new { success = true, data = result });
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("rate limit"))
            {
                _logger.LogWarning(ex, "Rate limit exceeded");
                return StatusCode(429, new {
                    error = "Rate limit exceeded",
                    message = ex.Message,
                    retryAfter = 60
                });
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogError(ex, "Configuration or API error");
                return StatusCode(500, new {
                    error = "API Error",
                    message = ex.Message
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generating content");
                return StatusCode(500, new {
                    error = "Failed to generate content",
                    message = "An unexpected error occurred. Please try again.",
                    details = ex.Message
                });
            }
        }

        [HttpGet("health")]
        public IActionResult Health()
        {
            return Ok(new { status = "healthy", timestamp = DateTime.UtcNow });
        }
    }
}
