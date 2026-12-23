using Microsoft.Extensions.Options;

namespace MyBackend.Modules.Calendar.Application;

public sealed record CalendarStatus(DateTimeOffset? LastReceivedUtc, bool Stale);

public interface ICalendarStatusService
{
    Task<CalendarStatus> GetStatusAsync(CancellationToken cancellationToken);
}

public sealed class CalendarStatusService(
    ICalendarEventStore store,
    TimeProvider timeProvider,
    IOptions<CalendarOptions> options) : ICalendarStatusService
{
    private readonly CalendarOptions _options = options.Value;

    public async Task<CalendarStatus> GetStatusAsync(CancellationToken cancellationToken)
    {
        if (!string.Equals(
                _options.Provider?.Trim(),
                CalendarOptions.MetaQuotesProvider,
                StringComparison.OrdinalIgnoreCase))
        {
            return new CalendarStatus(null, false);
        }

        var state = await store.GetStateAsync(cancellationToken);
        if (state.LastReceivedUtc is null)
        {
            return new CalendarStatus(null, true);
        }

        var threshold = TimeSpan.FromMinutes(Math.Max(1, _options.StaleAfterMinutes));
        var stale = timeProvider.GetUtcNow() - state.LastReceivedUtc.Value > threshold
            || state.TerminalConnected == false;
        return new CalendarStatus(state.LastReceivedUtc, stale);
    }
}
