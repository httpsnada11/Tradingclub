using System.Globalization;
using MyBackend.Modules.Calendar.Application;
using MyBackend.Modules.Calendar.Domain;
using MyBackend.Modules.Calendar.Domain.Ports;

namespace MyBackend.Modules.Calendar.Infrastructure;

/// <summary>
/// Reads events persisted by the MT5 ingest endpoint. Formatting happens here so
/// the public ICalendarQuery contract and frontend keep receiving display-ready
/// strings, exactly like the mock provider.
/// </summary>
public sealed class MetaQuotesDbEventProvider(ICalendarEventStore store) : IEconomicEventProvider
{
    public async Task<IReadOnlyList<EconomicEvent>> GetEventsAsync(CancellationToken cancellationToken)
    {
        var rows = await store.GetAllAsync(cancellationToken);
        return rows
            .Select(ToDomain)
            .OrderBy(value => value.StartsAtUtc)
            .ThenBy(value => value.Id, StringComparer.Ordinal)
            .ToList();
    }

    public async Task<IReadOnlyList<EconomicEvent>> GetEventsAsync(
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        EconomicImpact? impact,
        string? currency,
        CancellationToken cancellationToken)
    {
        var rows = await store.GetRangeAsync(fromUtc, toUtc, impact, currency, cancellationToken);
        return rows
            .Select(ToDomain)
            .OrderBy(value => value.StartsAtUtc)
            .ThenBy(value => value.Id, StringComparer.Ordinal)
            .ToList();
    }

    private static EconomicEvent ToDomain(CalendarStoredEvent row)
    {
        var forecast = CalendarValueFormatter.Format(row.Forecast, row.Digits, row.Multiplier, row.Unit);
        var previous = CalendarValueFormatter.Format(row.RevisedPrevious ?? row.Previous, row.Digits, row.Multiplier, row.Unit);
        var actual = CalendarValueFormatter.Format(row.Actual, row.Digits, row.Multiplier, row.Unit);

        return new(
            $"{row.SourceEventId}:{row.SourceValueId}",
            row.StartsAtUtc,
            row.Currency,
            row.Country,
            new LocalizedText(row.TitleEn, row.TitleEs ?? row.TitleEn),
            row.Impact,
            forecast,
            previous,
            actual,
            CalendarValueFormatter.DisplayUnit(row.Multiplier, row.Unit),
            row.ActualOutcome,
            row.Period);
    }
}

