# Calendar

Owner: Economic calendar and event schedule.

Status: customer read API, MetaQuotes ingest/status API, EF-backed storage,
domain/application/infrastructure and an in-memory provider are implemented.
Admin authoring remains a scaffold.

## Layout

```
calendar/
  CalendarModule.cs              # public module surface (manifest + DI + routes)
  CalendarOptions.cs             # provider switch + ingest/staleness settings
  Contracts/ICalendarQuery.cs    # public read contract for other modules
  Contracts/CalendarEventUpdated.cs # revision integration event
  api/customer/                  # /api/calendar/... + customer DTOs + validation
  api/ingest/                    # machine-only ingest + API-key filter + rate limit
  api/admin/README.md            # admin authoring scaffold
  application/                   # read/query, ingest, status, validation, formatting
  domain/                        # EconomicEvent, LocalizedText, ports
  infrastructure/                # mock feed, cache, EF store, MetaQuotes provider
```

## Customer API

Mapped under `/api/calendar` with the shared `CustomerOnly` policy applied once
at the route-group level:

| Route | Purpose |
| ----- | ------- |
| `GET /api/calendar/events?from&to&impact&currency&lang` | Events in a range (max 14 days), filtered by impact and currency. Timestamps are UTC ISO. |
| `GET /api/calendar/days?from&to&tz` | Per-day counts by impact, bucketed in the supplied IANA time zone. |
| `GET /api/calendar/next-high-impact` | Next upcoming high-impact event, or `null`. |
| `GET /api/calendar/status` | Last live-ingest timestamp and staleness flag. |

DTOs live in `api/customer`; domain entities are never returned. Input is
validated in the API layer (range order, 14-day cap, impact enum, currency,
language and IANA time zone).

## MetaQuotes ingest

`Calendar:Provider` selects `Mock` (default) or `MetaQuotes`. In MetaQuotes mode
the customer API is backed by `MetaQuotesDbEventProvider`, which reads the
`calendar_events` table through `ICalendarEventStore`.

`POST /api/calendar/ingest` bypasses the customer/admin JWT policies and uses the
`CalendarIngestAuthFilter` API key instead. Customer/admin JWTs are rejected with
`403`. Ingest validates every field, caps batches at
`Calendar:Ingest:MaxBatchSize`, upserts idempotently per
`(sourceEventId, sourceValueId)`, records the receipt (including empty
heartbeats), and publishes `calendar.eventUpdated` after a changed existing value
is saved. `calendar_ingest_state` stores the last receipt and change id.

The MQL5 service and operational setup live in
`tools/mt5-calendar-bridge/`.

## Public contract

Other modules consume the calendar only through
`MyBackend.Modules.Calendar.Contracts.ICalendarQuery`:

```csharp
Task<IReadOnlyList<CalendarEventSummary>> GetUpcomingAsync(int take, CancellationToken ct);
Task<CalendarEventSummary?> GetNextHighImpactAsync(CancellationToken ct);
```

The dashboard ticker depends on its own `ICalendarTickerProvider` port; a small
adapter in the dashboard's `infrastructure` calls `ICalendarQuery`. The dashboard
never imports calendar application, domain or infrastructure internals.

## Mock data

`InMemoryEconomicEventProvider` generates deterministic events relative to today
(UTC), so the current and next week always contain events for AUD, CAD, CHF, CNY,
EUR, GBP, JPY, USD and GLOBAL, a mix of impacts and some past events with actuals.
It remains the default `Mock` provider and is wrapped by
`CachingEconomicEventProvider`. With `Calendar:Provider=MetaQuotes`, events come
from the ingest endpoint instead and no cache or mock data is used.

## Production TODO

- Set `Calendar:Provider=MetaQuotes` and provide a strong `Calendar:Ingest:ApiKey` via environment/secret store; rotate the key and MT5 service input together.
- Apply EF migrations (including `AddCalendarActualOutcomeAndPeriod`) before enabling live ingest.
- Run `tools/mt5-calendar-bridge/TradingClubCalendarBridge.mq5` as an MT5 service on a host with terminal/calendar access; monitor MT5 Experts logs and `GET /api/calendar/status` for staleness.
- Expose ingest over HTTPS only; keep the ingest key out of source control, logs, and client bundles.
- Review Spanish title translations as new MetaQuotes event titles appear; unknown titles intentionally fall back to English.
- Confirm production logging/error handling does not expose `Authorization` or `X-Calendar-Api-Key` values.