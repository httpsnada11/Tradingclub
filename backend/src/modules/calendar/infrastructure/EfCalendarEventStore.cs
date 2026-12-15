using Microsoft.EntityFrameworkCore;
using MyBackend.Data;
using MyBackend.Modules.Calendar.Application;
using MyBackend.Modules.Calendar.Domain;

namespace MyBackend.Modules.Calendar.Infrastructure;

public sealed class EfCalendarEventStore(AppDbContext dbContext) : ICalendarEventStore
{
    private const int StateRowId = 1;

    public async Task<IReadOnlyList<CalendarStoredEvent>> GetAllAsync(CancellationToken cancellationToken)
    {
        var rows = await dbContext.Set<CalendarEventRecord>()
            .AsNoTracking()
            .OrderBy(value => value.StartsAtUtc)
            .ThenBy(value => value.SourceValueId)
            .ToListAsync(cancellationToken);

        return rows.Select(ToStored).ToList();
    }

    public async Task<CalendarUpsertResult> UpsertAsync(
        CalendarStoredEvent item,
        CancellationToken cancellationToken)
    {
        var entity = await dbContext.Set<CalendarEventRecord>().FindAsync(
            [item.SourceEventId, item.SourceValueId],
            cancellationToken);

        if (entity is null)
        {
            entity = new CalendarEventRecord();
            Apply(entity, item);
            dbContext.Set<CalendarEventRecord>().Add(entity);
            return new CalendarUpsertResult(CalendarUpsertKind.Inserted, item);
        }

        var changed = HasChanged(entity, item);
        Apply(entity, item, updateTimestamp: changed);
        return new CalendarUpsertResult(
            changed ? CalendarUpsertKind.Updated : CalendarUpsertKind.Unchanged,
            item);
    }

    public async Task RecordReceiptAsync(
        DateTimeOffset receivedAtUtc,
        long? lastChangeId,
        CancellationToken cancellationToken)
    {
        var state = await dbContext.Set<CalendarIngestStateRecord>()
            .FindAsync([StateRowId], cancellationToken);

        if (state is null)
        {
            state = new CalendarIngestStateRecord { Id = StateRowId };
            dbContext.Set<CalendarIngestStateRecord>().Add(state);
        }

        state.LastReceivedUtc = receivedAtUtc.UtcDateTime;
        if (lastChangeId is not null && (state.LastChangeId is null || lastChangeId > state.LastChangeId))
        {
            state.LastChangeId = lastChangeId;
        }

        state.UpdatedAtUtc = receivedAtUtc.UtcDateTime;
    }

    public async Task<CalendarStoreState> GetStateAsync(CancellationToken cancellationToken)
    {
        var state = await dbContext.Set<CalendarIngestStateRecord>()
            .AsNoTracking()
            .FirstOrDefaultAsync(value => value.Id == StateRowId, cancellationToken);

        if (state is null)
        {
            return new CalendarStoreState(null, null);
        }

        return new CalendarStoreState(
            state.LastReceivedUtc is null ? null : AsUtc(state.LastReceivedUtc.Value),
            state.LastChangeId);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken)
        => dbContext.SaveChangesAsync(cancellationToken);

    private static bool HasChanged(CalendarEventRecord entity, CalendarStoredEvent item)
    {
        return entity.StartsAtUtc != item.StartsAtUtc.UtcDateTime
            || entity.Country != item.Country
            || entity.Currency != item.Currency
            || entity.TitleEn != item.TitleEn
            || entity.TitleEs != item.TitleEs
            || entity.Impact != item.Impact
            || entity.Unit != item.Unit
            || entity.Multiplier != item.Multiplier
            || entity.Digits != item.Digits
            || entity.Forecast != item.Forecast
            || entity.Previous != item.Previous
            || entity.Actual != item.Actual
            || entity.RevisedPrevious != item.RevisedPrevious
            || entity.ActualOutcome != item.ActualOutcome
            || entity.Period != item.Period;
    }

    private static void Apply(
        CalendarEventRecord entity,
        CalendarStoredEvent item,
        bool updateTimestamp = true)
    {
        entity.SourceEventId = item.SourceEventId;
        entity.SourceValueId = item.SourceValueId;
        entity.StartsAtUtc = item.StartsAtUtc.UtcDateTime;
        entity.Country = item.Country;
        entity.Currency = item.Currency;
        entity.TitleEn = item.TitleEn;
        entity.TitleEs = item.TitleEs;
        entity.Impact = item.Impact;
        entity.Unit = item.Unit;
        entity.Multiplier = item.Multiplier;
        entity.Digits = item.Digits;
        entity.Forecast = item.Forecast;
        entity.Previous = item.Previous;
        entity.Actual = item.Actual;
        entity.RevisedPrevious = item.RevisedPrevious;
        entity.LastChangeId = item.LastChangeId;
        entity.ActualOutcome = item.ActualOutcome;
        entity.Period = item.Period;
        if (updateTimestamp)
        {
            entity.UpdatedAtUtc = item.UpdatedAtUtc.UtcDateTime;
        }
    }

    private static CalendarStoredEvent ToStored(CalendarEventRecord entity)
        => new(
            entity.SourceEventId,
            entity.SourceValueId,
            AsUtc(entity.StartsAtUtc),
            entity.Country,
            entity.Currency,
            entity.TitleEn,
            entity.TitleEs,
            entity.Impact,
            entity.Unit,
            entity.Multiplier,
            entity.Digits,
            entity.Forecast,
            entity.Previous,
            entity.Actual,
            entity.RevisedPrevious,
            entity.LastChangeId,
            AsUtc(entity.UpdatedAtUtc),
            entity.ActualOutcome,
            entity.Period);

    private static DateTimeOffset AsUtc(DateTime value)
        => new(DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
