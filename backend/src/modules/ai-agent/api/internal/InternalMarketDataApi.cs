using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MyBackend.Data;
using MyBackend.Modules.AiAgent.Infrastructure;
using MyBackend.Modules.Calendar.Contracts;
using MyBackend.Modules.News.Contracts;
using MyBackend.Shared.Security;

namespace MyBackend.Modules.AiAgent.Api.Internal;

/// <summary>
/// Read-only internal market context endpoint consumed by xmarkets-ai (Python).
/// Returns strictly real data: live economic calendar events (ICalendarQuery) supporting
/// Day, Week, and Month ranges, plus live Finnhub market news headlines (INewsQuery).
/// Zero synthetic/mock OHLCV bars.
/// </summary>
public static class InternalMarketDataApi
{
    private const int MaxRangeDays = 35;

    public static IEndpointRouteBuilder MapInternalMarketDataApi(this IEndpointRouteBuilder app)
    {
        app.MapGet("/internal/v1/market/ohlcv", async (
            string? symbol,
            string? timeframe,
            int? bars,
            string? target_date,
            string? date_from,
            string? date_to,
            string? currencies,
            string? impact,
            HttpContext http,
            AppDbContext db,
            ICalendarQuery calendarQuery,
            INewsQuery newsQuery,
            IOptions<AiAgentOptions> opts,
            CancellationToken ct) =>
        {
            var authHeader = SensitiveHeaders.Get(http, "Authorization") ?? string.Empty;
            if (!authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                return Results.Json(new { error_code = "UNAUTHORIZED" }, statusCode: 401);
            }

            var token = authHeader["Bearer ".Length..].Trim();
            if (!ServiceJwtHelper.TryVerifyHs256Token(token, opts.Value.ServiceJwtSecret, opts.Value.PythonIssuer, out _))
            {
                return Results.Json(new { error_code = "UNAUTHORIZED" }, statusCode: 401);
            }

            var resolvedSymbol = string.IsNullOrWhiteSpace(symbol) ? "XAUUSD" : symbol.Trim().ToUpperInvariant();
            var now = DateTimeOffset.UtcNow;

            IReadOnlyList<CalendarEventSummary> calendarEvents;
            string dateWindowLabel;
            if (!string.IsNullOrWhiteSpace(date_from)
                && DateOnly.TryParse(date_from.Trim(), out var parsedFrom))
            {
                var parsedTo = !string.IsNullOrWhiteSpace(date_to)
                    && DateOnly.TryParse(date_to.Trim(), out var dt)
                    ? dt
                    : parsedFrom;
                if (parsedTo < parsedFrom)
                {
                    (parsedFrom, parsedTo) = (parsedTo, parsedFrom);
                }
                if (parsedTo.DayNumber - parsedFrom.DayNumber > MaxRangeDays)
                {
                    parsedTo = parsedFrom.AddDays(MaxRangeDays);
                }

                var startUtc = new DateTimeOffset(parsedFrom.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
                var endUtc = new DateTimeOffset(parsedTo.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc));
                calendarEvents = await calendarQuery.GetEventsInRangeAsync(startUtc, endUtc, currency: null, ct);
                dateWindowLabel = $"{parsedFrom:yyyy-MM-dd}..{parsedTo:yyyy-MM-dd}";
            }
            else if (!string.IsNullOrWhiteSpace(target_date)
                && DateOnly.TryParse(target_date.Trim(), out var parsedDate))
            {
                var startUtc = new DateTimeOffset(parsedDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
                var endUtc = startUtc.AddDays(1).AddSeconds(-1);
                calendarEvents = await calendarQuery.GetEventsInRangeAsync(startUtc, endUtc, currency: null, ct);
                dateWindowLabel = parsedDate.ToString("yyyy-MM-dd");
            }
            else
            {
                calendarEvents = await calendarQuery.GetUpcomingAsync(25, ct);
                dateWindowLabel = "upcoming";
            }

            // Optional comma-separated currency filter (e.g. "USD,EUR").
            HashSet<string>? allowedCurrencies = null;
            if (!string.IsNullOrWhiteSpace(currencies))
            {
                allowedCurrencies = currencies
                    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Select(c => c.ToUpperInvariant())
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
            }

            var normalizedImpact = string.IsNullOrWhiteSpace(impact) || impact.Equals("all", StringComparison.OrdinalIgnoreCase)
                ? null
                : impact.Trim().ToLowerInvariant();

            var filteredCalendar = calendarEvents
                .Where(e => allowedCurrencies is not { Count: > 0 } || allowedCurrencies.Contains(e.Currency))
                .Where(e => normalizedImpact is null || string.Equals(e.Impact, normalizedImpact, StringComparison.OrdinalIgnoreCase))
                .ToList();

            var events = new List<object>(filteredCalendar.Count + 8);
            foreach (var ev in filteredCalendar)
            {
                events.Add(new
                {
                    id = ev.Id,
                    kind = "calendar",
                    title = ev.TitleEn,
                    currency = ev.Currency,
                    impact = ev.Impact,
                    publisher = "TradingClub Live Calendar",
                    published_at_utc = ev.StartsAtUtc,
                    forecast = ev.Forecast,
                    bias = "neutral",
                    summary = $"{ev.Currency} {ev.Impact}-impact on {ev.StartsAtUtc:yyyy-MM-dd HH:mm} UTC" +
                              (string.IsNullOrWhiteSpace(ev.Forecast) ? "" : $" fc={ev.Forecast}")
                });
            }

            var headlines = await newsQuery.LatestHeadlinesAsync(12, ct);
            var matchedNews = headlines;
            if (resolvedSymbol.Length >= 3)
            {
                var terms = ExtractSymbolTerms(resolvedSymbol);
                var specific = headlines
                    .Where(h => terms.Any(t => h.Title.Contains(t, StringComparison.OrdinalIgnoreCase)))
                    .ToList();
                if (specific.Count > 0)
                {
                    matchedNews = specific;
                }
            }

            foreach (var n in matchedNews.Take(6))
            {
                events.Add(new
                {
                    id = n.Url,
                    kind = "news",
                    title = n.Title,
                    currency = (string?)null,
                    impact = "medium",
                    publisher = n.SourceName,
                    published_at_utc = n.PublishedAtUtc,
                    forecast = (string?)null,
                    bias = "neutral",
                    summary = n.Title
                });
            }

            var resolvedTimeframe = string.IsNullOrWhiteSpace(timeframe) ? "H1" : timeframe.Trim().ToUpperInvariant();
            var barLimit = Math.Clamp(bars ?? 120, 1, 500);
            var barRows = await db.Mt5MarketBars
                .AsNoTracking()
                .Where(b => b.Symbol == resolvedSymbol && b.Timeframe == resolvedTimeframe)
                .OrderByDescending(b => b.BarTimeUtc)
                .Take(barLimit)
                .ToListAsync(ct);

            barRows.Reverse();
            var ohlcvBars = barRows.Select(b => new
            {
                timestamp = DateTime.SpecifyKind(b.BarTimeUtc, DateTimeKind.Utc),
                open = (double)b.Open,
                high = (double)b.High,
                low = (double)b.Low,
                close = (double)b.Close,
                volume = b.Volume,
            }).ToArray();

            var sourceSystem = ohlcvBars.Length > 0
                ? "tradingclub-mt5-bars+live-calendar+finnhub"
                : "tradingclub-live-calendar+finnhub";

            // Strictly real MT5 CopyRates bars; empty array if no terminal has synced bars for this symbol yet.
            return Results.Ok(new
            {
                symbol = resolvedSymbol,
                timeframe = resolvedTimeframe,
                target_date = dateWindowLabel,
                bars = ohlcvBars,
                events,
                provenance = new
                {
                    source_system = sourceSystem,
                    calculation_version = "2.0.0",
                    data_as_of_utc = now,
                    is_stale = false,
                    sample_size = events.Count + ohlcvBars.Length
                }
            });
        })
        .WithTags("InternalAI")
        .AllowAnonymous();

        return app;
    }

    private static string[] ExtractSymbolTerms(string symbol) => symbol switch
    {
        "XAUUSD" or "GOLD" => new[] { "gold", "xau", "fed", "dollar", "usd", "treasury", "inflation" },
        "EURUSD" => new[] { "euro", "eur", "ecb", "dollar", "usd", "fed" },
        "GBPUSD" => new[] { "pound", "gbp", "sterling", "boe", "uk", "dollar", "usd" },
        "USDJPY" => new[] { "yen", "jpy", "boj", "japan", "dollar", "usd" },
        "BTCUSD" => new[] { "bitcoin", "btc", "crypto", "dollar", "fed" },
        _ => new[] { symbol[..Math.Min(3, symbol.Length)], "fed", "dollar" },
    };
}
