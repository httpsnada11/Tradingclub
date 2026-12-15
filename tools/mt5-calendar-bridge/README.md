# MT5 calendar bridge

A MetaQuotes Language 5 service that reads the terminal's built-in economic
calendar and posts it to the TradingClub backend.

## Data flow

1. The service reads the current calendar change id with `CalendarValueLast`.
2. On startup it loads `CalendarValueHistory` for the configured window
   (default: 1 day back, 14 days ahead) and sends it in batches.
3. It then polls `CalendarValueLast` every `InpPollSeconds`. New or revised
   values are sent as JSON. The change id is only advanced after the backend
   accepts the batch, so a failed POST is retried with the same data.
4. Empty heartbeat batches are sent when nothing has changed so the backend can
   report the feed as fresh.
5. The backend validates, upserts and serves the events to the customer app.

Set the MT5 terminal UI language to **English** so `MqlCalendarEvent.name` is an
English title. The backend uses that title as the translation key for Spanish;
titles already localized by a non-English terminal simply fall back to the
terminal language.

Times are converted from trade-server time to UTC on every batch. The offset is
derived with `TimeTradeServer() - TimeGMT()` rather than hard-coded. If the
terminal is online and its clock is correct this tracks the broker's current
server offset; values around a DST transition are re-sent by the change-id poll
if MetaQuotes revises them.

## Install

1. In MetaTrader 5, open **File > Open Data Folder**.
2. Copy `TradingClubCalendarBridge.mq5` to `MQL5/Services/`.
3. Open it in MetaEditor and press **Compile** (F7).
4. In the terminal, open **Tools > Options > Expert Advisors** and add the
   backend host to **Allow WebRequest for listed URL**. For example:
   `https://api.example.com`
   Without this, `WebRequest` returns `-1`.
5. Open **Navigator > Services**, select `TradingClubCalendarBridge`, and run
   it. Services continue while the terminal is running.
6. Set the inputs in the service properties (or edit the defaults before
   compiling):
   - `InpBackendUrl`: full URL including `/api/calendar/ingest`. The default is
     `http://127.0.0.1:5280/api/calendar/ingest`, matching the backend `http`
     launch profile; replace it with your deployed HTTPS endpoint.
   - `InpApiKey`: the backend `Calendar:Ingest:ApiKey` value.
   - `InpApiKeyHeader`: must match `Calendar:Ingest:ApiKeyHeader` (default
     `X-Calendar-Api-Key`).
   - `InpPollSeconds`: polling interval, minimum 10 seconds.
   - `InpHeartbeatSeconds`: how often to send an empty batch when idle.
   - `InpInitialPastDays` / `InpInitialFutureDays`: initial history window.
   - `InpMaxBatch`: values per request. Keep it below the backend
     `Calendar:Ingest:MaxBatchSize`.
   - `InpTimeoutMs` / `InpMaxRetries`: HTTP timeout and retry count. Retries use
     bounded exponential backoff.
7. Confirm the backend logs accepted batches and `GET /api/calendar/status`
   reports `stale: false` for a customer session.

## Backend configuration

Set the provider to MetaQuotes and configure the machine credential:

```json
{
  "Calendar": {
    "Provider": "MetaQuotes",
    "StaleAfterMinutes": 180,
    "Ingest": {
      "ApiKey": "replace-with-a-long-random-secret",
      "ApiKeyHeader": "X-Calendar-Api-Key",
      "MaxBatchSize": 1000
    }
  }
}
```

Never commit the real key. Prefer environment variables such as
`Calendar__Ingest__ApiKey` or your deployment secret store.

## Rotation

1. Generate a new random key and deploy it to the backend configuration.
2. Update `InpApiKey` in the MT5 service properties and restart the service.
3. The backend accepts only the current key, so old keys stop working
   immediately.

## Security notes

- The service uses a dedicated API key. Customer and admin JWTs are rejected
  with `403` even if they also send the key.
- Missing or incorrect keys return `401`; repeated requests are rate-limited by
  the backend.
- The bridge never prints the key or request headers. It logs only HTTP status,
  terminal error codes, and skipped event/country ids.
- Use HTTPS for any endpoint outside localhost.
