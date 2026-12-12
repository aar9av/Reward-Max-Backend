using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;

namespace RewardMax.Api.Controllers;

/// <summary>
/// Caches and serves external brand/platform icon images with CORS headers
/// so Flutter Web CanvasKit can render remote PNG favicons/logos cleanly.
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("api/logos")]
public sealed class LogosController(
    IHttpClientFactory httpClientFactory,
    IMemoryCache memoryCache) : ControllerBase
{
    private const int MaxBytes = 512 * 1024;

    private sealed record CachedLogo(byte[] Bytes, string ContentType);

    [HttpGet("proxy")]
    [ResponseCache(Duration = 86400)]
    public async Task<IActionResult> ProxyLogo(
        [FromQuery] string url,
        CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return BadRequest();
        }

        var cacheKey = $"logo_proxy:{uri}";
        if (memoryCache.TryGetValue(cacheKey, out CachedLogo? cached) && cached is not null)
        {
            return File(cached.Bytes, cached.ContentType);
        }

        try
        {
            var client = httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(5);

            using var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return NotFound();
            }

            var contentType = response.Content.Headers.ContentType?.MediaType ?? "image/png";
            if (!contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest();
            }

            var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            if (bytes.Length == 0 || bytes.Length > MaxBytes)
            {
                return NotFound();
            }

            var entry = new CachedLogo(bytes, contentType);
            memoryCache.Set(cacheKey, entry, TimeSpan.FromHours(24));

            return File(bytes, contentType);
        }
        catch
        {
            return NotFound();
        }
    }
}
