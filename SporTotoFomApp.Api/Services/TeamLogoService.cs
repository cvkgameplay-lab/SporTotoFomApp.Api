using Microsoft.Extensions.Options;
using System.Collections.Concurrent;
using System.Net.Http.Headers;

namespace SporTotoFomApp.Api.Services;

public sealed class TeamLogoService
{
    private static readonly ConcurrentDictionary<int, SemaphoreSlim> DownloadLocks = new();
    private static readonly IReadOnlyDictionary<string, string> SupportedContentTypes =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["image/png"] = ".png",
            ["image/jpeg"] = ".jpg",
            ["image/webp"] = ".webp",
            ["image/gif"] = ".gif"
        };

    private readonly HttpClient _httpClient;
    private readonly TeamLogoOptions _options;
    private readonly string _cacheDirectory;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ILogger<TeamLogoService> _logger;

    public TeamLogoService(
        HttpClient httpClient,
        IOptions<TeamLogoOptions> options,
        IWebHostEnvironment environment,
        IHttpContextAccessor httpContextAccessor,
        ILogger<TeamLogoService> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _cacheDirectory = Path.GetFullPath(
            Path.Combine(environment.ContentRootPath, _options.CacheDirectory));
        _httpContextAccessor = httpContextAccessor;
        _logger = logger;
    }

    public async Task<IReadOnlyDictionary<int, string>> ResolveAsync(
        IEnumerable<int?> providerTeamIds,
        CancellationToken cancellationToken = default)
    {
        var ids = providerTeamIds
            .Where(x => x is > 0)
            .Select(x => x!.Value)
            .Distinct()
            .ToList();

        if (ids.Count == 0)
        {
            return new Dictionary<int, string>();
        }

        Directory.CreateDirectory(_cacheDirectory);

        var tasks = ids.Select(id => ResolveOneAsync(id, cancellationToken));
        var resolved = await Task.WhenAll(tasks);

        return resolved
            .Where(x => x.LogoUrl != null)
            .ToDictionary(x => x.ProviderTeamId, x => x.LogoUrl!);
    }

    private async Task<ResolvedTeamLogo> ResolveOneAsync(
        int providerTeamId,
        CancellationToken cancellationToken)
    {
        var cachedFile = FindCachedFile(providerTeamId);
        if (cachedFile != null)
        {
            return new ResolvedTeamLogo(providerTeamId, BuildPublicUrl(cachedFile));
        }

        if (!_options.LicenseConfirmed ||
            string.IsNullOrWhiteSpace(_options.SourceUrlTemplate))
        {
            return new ResolvedTeamLogo(providerTeamId, null);
        }

        var downloadLock = DownloadLocks.GetOrAdd(providerTeamId, _ => new SemaphoreSlim(1, 1));
        await downloadLock.WaitAsync(cancellationToken);
        try
        {
            cachedFile = FindCachedFile(providerTeamId);
            if (cachedFile != null)
            {
                return new ResolvedTeamLogo(providerTeamId, BuildPublicUrl(cachedFile));
            }

            var sourceUrl = _options.SourceUrlTemplate.Replace(
                "{providerTeamId}",
                providerTeamId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                StringComparison.Ordinal);

            if (!Uri.TryCreate(sourceUrl, UriKind.Absolute, out var sourceUri) ||
                sourceUri.Scheme != Uri.UriSchemeHttps)
            {
                _logger.LogWarning("Team logo source URL is not a valid HTTPS URL.");
                return new ResolvedTeamLogo(providerTeamId, null);
            }

            using var response = await _httpClient.GetAsync(
                sourceUri,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);

            if (!response.IsSuccessStatusCode ||
                !TryGetExtension(response.Content.Headers.ContentType, out var extension))
            {
                return new ResolvedTeamLogo(providerTeamId, null);
            }

            if (response.Content.Headers.ContentLength > _options.MaxFileSizeBytes)
            {
                return new ResolvedTeamLogo(providerTeamId, null);
            }

            var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            if (bytes.Length == 0 || bytes.Length > _options.MaxFileSizeBytes)
            {
                return new ResolvedTeamLogo(providerTeamId, null);
            }

            var fileName = $"{providerTeamId}{extension}";
            await File.WriteAllBytesAsync(
                Path.Combine(_cacheDirectory, fileName),
                bytes,
                cancellationToken);

            return new ResolvedTeamLogo(providerTeamId, BuildPublicUrl(fileName));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Team logo {ProviderTeamId} could not be cached.", providerTeamId);
            return new ResolvedTeamLogo(providerTeamId, null);
        }
        finally
        {
            downloadLock.Release();
        }
    }

    private string? FindCachedFile(int providerTeamId)
    {
        return SupportedContentTypes.Values
            .Select(extension => $"{providerTeamId}{extension}")
            .FirstOrDefault(fileName => File.Exists(Path.Combine(_cacheDirectory, fileName)));
    }

    private string BuildPublicUrl(string fileName)
    {
        var requestPath = $"{_options.RequestPath.TrimEnd('/')}/{fileName}";
        var request = _httpContextAccessor.HttpContext?.Request;
        return request is null
            ? requestPath
            : $"{request.Scheme}://{request.Host}{request.PathBase}{requestPath}";
    }

    private static bool TryGetExtension(MediaTypeHeaderValue? contentType, out string extension)
    {
        return SupportedContentTypes.TryGetValue(
            contentType?.MediaType ?? string.Empty,
            out extension!);
    }

    private sealed record ResolvedTeamLogo(int ProviderTeamId, string? LogoUrl);
}
