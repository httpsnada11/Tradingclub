using System.Xml;
using System.Xml.Linq;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MyBackend.Modules.News.Application;
using MyBackend.Modules.News.Domain.Ports;

namespace MyBackend.Modules.News.Infrastructure;

public sealed class CointelegraphRssCoverSource : INewsCoverSource
{
    internal const string HttpClientName = "News.CointelegraphRss";
    private const int MaxFeedBytes = 1024 * 1024;
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(10);
    private static readonly XNamespace MediaNamespace = "http://search.yahoo.com/mrss/";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IOptionsMonitor<NewsOptions> _options;
    private readonly IHostEnvironment _environment;
    private readonly TimeProvider _clock;
    private readonly ILogger<CointelegraphRssCoverSource> _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private IReadOnlyDictionary<string, string>? _cachedCovers;
    private DateTimeOffset _cachedAtUtc;

    public CointelegraphRssCoverSource(
        IHttpClientFactory httpClientFactory,
        IOptionsMonitor<NewsOptions> options,
        IHostEnvironment environment,
        TimeProvider clock,
        ILogger<CointelegraphRssCoverSource> logger)
    {
        _httpClientFactory = httpClientFactory;
        _options = options;
        _environment = environment;
        _clock = clock;
        _logger = logger;
    }

    public async Task<IReadOnlyDictionary<string, string>?> GetCoversAsync(CancellationToken cancellationToken)
    {
        var options = _options.CurrentValue;
        if (!IsEnabled(options))
        {
            return null;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var now = _clock.GetUtcNow();
            if (_cachedCovers is not null && now - _cachedAtUtc < CacheDuration)
            {
                return _cachedCovers;
            }

            var covers = await FetchAsync(options, cancellationToken);
            if (covers is not null)
            {
                _cachedCovers = covers;
                _cachedAtUtc = now;
            }

            return covers;
        }
        finally
        {
            _gate.Release();
        }
    }

    private bool IsEnabled(NewsOptions options) => options.Rss.Enabled ?? _environment.IsDevelopment();

    private async Task<IReadOnlyDictionary<string, string>?> FetchAsync(
        NewsOptions options,
        CancellationToken cancellationToken)
    {
        var url = string.IsNullOrWhiteSpace(options.Rss.CointelegraphUrl)
            ? "https://cointelegraph.com/rss"
            : options.Rss.CointelegraphUrl.Trim();

        try
        {
            var client = _httpClientFactory.CreateClient(HttpClientName);
            using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "Cointelegraph RSS feed returned status {StatusCode}; skipping image enrichment.",
                    (int)response.StatusCode);
                return null;
            }

            if (!IsXmlMediaType(response.Content.Headers.ContentType?.MediaType))
            {
                _logger.LogWarning(
                    "Cointelegraph RSS feed returned non-XML content; skipping image enrichment.");
                return null;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            var bytes = await ReadCappedAsync(stream, MaxFeedBytes, cancellationToken);
            var covers = Parse(bytes, options);
            _logger.LogInformation("Cointelegraph RSS feed parsed. Covers={Count}", covers.Count);
            return covers;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("Cointelegraph RSS fetch timed out; skipping image enrichment.");
            return null;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(
                "Cointelegraph RSS fetch failed ({Reason}); skipping image enrichment.",
                ex.Message);
            return null;
        }
        catch (XmlException ex)
        {
            _logger.LogWarning(
                "Cointelegraph RSS feed was not valid XML ({Reason}); skipping image enrichment.",
                ex.Message);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                "Cointelegraph RSS enrichment failed ({Reason}); skipping image enrichment.",
                ex.Message);
            return null;
        }
    }

    private static IReadOnlyDictionary<string, string> Parse(byte[] bytes, NewsOptions options)
    {
        using var input = new MemoryStream(bytes);
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null
        };
        using var reader = XmlReader.Create(input, settings);
        var document = XDocument.Load(reader);

        var covers = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var item in document.Descendants("item"))
        {
            var title = NewsTitle.Normalize(item.Element("title")?.Value);
            if (title.Length == 0)
            {
                continue;
            }

            var cover = (string?)item.Element(MediaNamespace + "content")?.Attribute("url");
            if (!NewsImage.IsAllowedCover(cover, options.Images.AllowedImageHosts))
            {
                continue;
            }

            covers[title] = cover!.Trim();
        }

        return covers;
    }

    private static bool IsXmlMediaType(string? mediaType) =>
        !string.IsNullOrWhiteSpace(mediaType)
        && mediaType.Contains("xml", StringComparison.OrdinalIgnoreCase);

    private static async Task<byte[]> ReadCappedAsync(Stream stream, int maxBytes, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[16 * 1024];
        while (true)
        {
            var read = await stream.ReadAsync(chunk, cancellationToken);
            if (read == 0)
            {
                break;
            }

            if (buffer.Length + read > maxBytes)
            {
                throw new InvalidOperationException("Cointelegraph RSS feed exceeded the size cap.");
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }
}
