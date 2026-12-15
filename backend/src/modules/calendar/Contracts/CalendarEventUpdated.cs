using MyBackend.Shared.Events;

namespace MyBackend.Modules.Calendar.Contracts;

/// <summary>
/// Integration event published after an existing MetaQuotes event value is
/// revised. Consumers subscribe through the shared event bus only; they do not
/// depend on calendar storage or provider internals.
/// </summary>
public sealed record CalendarEventUpdated(
    string Id,
    long SourceEventId,
    long SourceValueId,
    string Currency,
    string Impact,
    DateTimeOffset StartsAtUtc) : IntegrationEvent("calendar.eventUpdated");
