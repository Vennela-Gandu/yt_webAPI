using YouTubeCreator.Models;

namespace YouTubeCreator.Services
{
    public interface IContentGenerationService
    {
        Task<ContentResponse> GenerateContentAsync(ContentRequest request);
    }
}
