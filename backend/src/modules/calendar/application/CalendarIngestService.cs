using Microsoft.Extensions.Options;
using MyBackend.Modules.Calendar.Contracts;
using MyBackend.Shared.Events;

namespace MyBackend.Modules.Calendar.Application;

public sealed record CalendarIngestError(int Index, IReadOnlyList<string> Messages);

public sealed record CalendarIngestResult(
    int Inserted,
    int Updated,
    int Unchanged,
    int Rejected,
    IReadOnlyList<CalendarIngestError> Errors);

public interface ICalendarIngestService
{
    Task<CalendarIngestResult> IngestAsync(
        IReadOnlyList<CalendarEventInput> events,
        long? lastChangeId,
        bool? terminalConnected,
        CancellationToken cancellationToken);
}

public sealed class CalendarIngestService(
    ICalendarEventStore store,
    IEventBus eventBus,
    TimeProvider timeProvider,
    IOptions<CalendarOptions> options) : ICalendarIngestService
{
    private readonly CalendarOptions _options = options.Value;

    public async Task<CalendarIngestResult> IngestAsync(
        IReadOnlyList<CalendarEventInput> events,
        long? lastChangeId,
        bool? terminalConnected,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var errors = new List<CalendarIngestError>();
        var valid = new Dictionary<(long EventId, long ValueId), (int Index, CalendarStoredEvent Item)>();

        for (var index = 0; index < events.Count; index++)
        {
            if (CalendarIngestValidator.TryCreate(events[index], _options, now, out var stored, out var messages))
            {
                // A batch may contain repeated revisions of one value. Last write wins.
                valid[(stored!.SourceEventId, stored.SourceValueId)] = (index, stored);
            }
            else
            {
                errors.Add(new CalendarIngestError(index, messages));
            }
        }

        var inserted = 0;
        var updated = 0;
        var unchanged = 0;
        var revisions = new List<CalendarStoredEvent>();
        long? receiptChangeId = lastChangeId is >= 0 ? lastChangeId : null;

        foreach (var (_, item) in valid.Values.OrderBy(pair => pair.Index))
        {
            var result = await store.UpsertAsync(item, cancellationToken);
            switch (result.Kind)
            {
                case CalendarUpsertKind.Inserted:
                    inserted++;
                    break;
                case CalendarUpsertKind.Updated:
                    updated++;
                    revisions.Add(result.Event);
                    break;
                default:
                    unchanged++;
                    break;
            }

            if (receiptChangeId is null || item.LastChangeId > receiptChangeId)
            {
                receiptChangeId = item.LastChangeId;
            }
        }

        await store.RecordReceiptAsync(now, receiptChangeId, terminalConnected, cancellationToken);
        await store.SaveChangesAsync(cancellationToken);

        foreach (var revision in revisions)
        {
            await eventBus.PublishAsync(
                new CalendarEventUpdated(
                    revision.SourceValueId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    revision.SourceEventId,
                    revision.SourceValueId,
                    revision.Currency,
                    CalendarImpactMapper.ToWire(revision.Impact),
                    revision.StartsAtUtc),
                cancellationToken);
        }

        return new CalendarIngestResult(inserted, updated, unchanged, errors.Count, errors);
    }
}
