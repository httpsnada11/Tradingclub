# Calendar Operations Runbook

## Scope
Production operation of the economic calendar pipeline:
`MT5 terminal + TradingClubCalendarBridge (MQL5 service) -> POST /api/calendar/ingest -> DB -> customer calendar API/UI`.

Do not replace this design. Do not connect the bridge to production DB directly.

## Required production settings (backend)
Set via environment variables / secret store (never commit real values):

- `Calendar__Provider=MetaQuotes`
- `Calendar__Ingest__ApiKey=<long random secret>` (required in Production/Staging when provider is MetaQuotes)
- `Calendar__Ingest__ApiKeyHeader=X-Calendar-Api-Key` (or custom; must match MT5 input)
- `Calendar__ServerTimeZone=America/New_York` (base DST rule; required in Production/Staging when provider is MetaQuotes; no default assumed)
- `Calendar__ServerTimeZoneShiftHours=7` (fixed whole-hour shift applied on top of base timezone local time; required in Production/Staging when provider is MetaQuotes; no default assumed)
- `Calendar__StaleAfterMinutes=15` (default; configurable)
- `ConnectionStrings__DefaultConnection`, `Jwt__Key`, `SeedAdmin__Password`, `News__Finnhub__ApiKey` as required by startup guard

Startup guard behavior:
- Production/Staging: fails startup with a clear message when `Calendar:Provider` is `MetaQuotes` and `Calendar:Ingest:ApiKey` is missing/empty.
- Production/Staging: fails startup when `Calendar:Provider` is `MetaQuotes` and `Calendar:ServerTimeZone` is missing/invalid.
- Production/Staging: fails startup when `Calendar:Provider` is `MetaQuotes` and `Calendar:ServerTimeZoneShiftHours` is missing/invalid (integer -14..14).
- The key value is never logged/printed by the guard.
- Existing placeholder/connection/JWT/seed checks remain enforced.

## Bridge host (Windows, always-on)
Recommended host: **Windows VPS with auto-login** (or always-on Windows server session). A laptop is a single point of failure (sleep, updates, network, power).

### Install
1. Install MetaTrader 5 and sign in to the broker account that provides the required economic calendar.
2. In MT5: **File > Open Data Folder**.
3. Copy `tools/mt5-calendar-bridge/TradingClubCalendarBridge.mq5` to `MQL5/Services/`.
4. Open in MetaEditor and compile (F7).
5. In MT5: **Tools > Options > Expert Advisors** enable WebRequest for the backend origin and add the exact origin to the allowlist.
   - Local example: `http://127.0.0.1:5280` (use `127.0.0.1` consistently with the URL below)
   - Production: `https://<api-host>` (HTTPS only outside localhost)
6. In **Navigator > Services**, start `TradingClubCalendarBridge`.

### Required bridge inputs
- `InpBackendUrl`: full ingest URL including path `/api/calendar/ingest`
  - Local default: `http://127.0.0.1:5280/api/calendar/ingest`
  - Production: `https://<api-host>/api/calendar/ingest`
- `InpApiKey`: same value as `Calendar:Ingest:ApiKey` (secret; never commit)
- `InpApiKeyHeader`: must match `Calendar:Ingest:ApiKeyHeader` (default `X-Calendar-Api-Key`)
- `InpPollSeconds` (>=10), `InpHeartbeatSeconds`, `InpInitialPastDays`, `InpInitialFutureDays`, `InpMaxBatch` (<= backend `MaxBatchSize`), timeouts/retries as needed.

### Terminal auto-start after reboot
Configure all of these (operator-verified per host image):
- Windows user auto-login for the dedicated bridge account (VPS/ops policy).
- Start MT5 on login (Startup folder or Scheduled Task "At log on" with highest privileges as needed).
- Ensure the `TradingClubCalendarBridge` service is started after MT5 starts.

Service resume by itself after MT5 restart/reboot: **UNVERIFIED until tested**. Do not assume auto-resume; verify on the target host.

## Reboot / restart test checklist
Run after initial setup and after any host/MT5/bridge change:
- [ ] Reboot Windows host.
- [ ] Confirm auto-login/session established (VPS).
- [ ] Confirm MT5 terminal started and is logged in to broker.
- [ ] Confirm `TradingClubCalendarBridge` service is running (Navigator > Services). If not, document manual start step and fix autostart.
- [ ] Confirm MT5 Experts/Journal logs show bridge startup, history send/heartbeat, no auth/URL/WebRequest errors.
- [ ] Confirm backend receives ingest (backend logs show accepted batch/heartbeat; no 401/403/413/429 spikes).
- [ ] Confirm `GET /api/calendar/health` returns `200 {"provider":"MetaQuotes","stale":false}` when fresh.
- [ ] Confirm authenticated `GET /api/calendar/status` shows recent `lastReceivedUtc` and `stale:false`.
- [ ] Confirm customer calendar UI no longer shows stale notice after fresh receipt.
- [ ] Record result/date/host in ops ticket. Mark any failed auto-resume step as UNVERIFIED/fix required.

## Monitoring / health
- Uptime monitor (no auth, no secrets): `GET /api/calendar/health`
  - `200` body: `{"provider":"MetaQuotes","stale":false}` when feed is fresh.
  - `503` body: `{"provider":"MetaQuotes","stale":true}` when no receipt, receipt too old, or latest heartbeat reported `terminalConnected:false`.
  - Response contains no timestamps, IDs, or keys. Rate-limited.
- Authenticated diagnostic (customer login required): `GET /api/calendar/status` -> `{ lastReceivedUtc, stale }`.
- Existing `/health` remains unchanged (`{"status":"ok"}`).

Meaning:
- Heartbeat updates `lastReceivedUtc` (bridge alive / backend receiving).
- `terminalConnected=false` means MT5 terminal reported no broker connection; status becomes stale even if heartbeats arrive.
- Missing `terminalConnected` (older bridge) keeps backward-compatible behavior: freshness based on receipt age only.

## DST / broker server-time conversion
Broker-observed rule (operator-provided): server follows US DST dates, with **UTC+2 in winter** and **UTC+3 in summer**, switching when the US does. Last observed change: UTC+3 -> UTC+2 on 2026-11-01.

Configured model:
- `Calendar:ServerTimeZone = America/New_York` (base DST rule)
- `Calendar:ServerTimeZoneShiftHours = 7` (fixed whole-hour shift)
- Server clock is modeled as **America/New_York local wall time + 7 hours**.
- This yields server UTC offsets **+7200** (NY EST, UTC-5 + 7h) in winter and **+10800** (NY EDT, UTC-4 + 7h) in summer, matching the observed broker behavior.

Conversion behavior:
- Bridge sends `startsAtServer` (raw server-local wall time, no offset), `serverGmtOffsetSecondsAtSend` (rounded to nearest 15 minutes), and `startsAtUtc` for backward compatibility.
- Backend converts `startsAtServer` to UTC by subtracting the fixed shift to get base America/New_York local time, then converting that base local time to UTC using the timezone rule at the event's own time.
- Ambiguous or nonexistent local times are rejected clearly. With a +7h shift, ambiguous/skipped server-clock times are derived from the model (base NY transition + 7h), not from hardcoded New York clock times.
- `serverGmtOffsetSecondsAtSend` sanity check expects exactly `+7200` or `+10800` per this model (for the event's computed offset).
- If `startsAtServer` is provided but timezone/shift config is missing or invalid, ingest rejects the item and Production/Staging startup fails loudly (no silent fallback).
- If `startsAtServer` is absent (older bridge payload), backend uses provided `startsAtUtc` (legacy behavior).

Examples (model):
- 2026-03-08 08:30:00 server (before US spring forward; NY 01:30 EST) => UTC+2 => 2026-03-08 06:30:00Z.
- 2026-03-08 09:30:00 server (NY 02:30 nonexistent) => rejected.
- 2026-03-08 10:30:00 server (NY 03:30 EDT) => UTC+3 => 2026-03-08 07:30:00Z.
- 2026-03-15 15:00:00 server (between US and EU DST changes) => UTC+3 => 2026-03-15 12:00:00Z.
- 2026-10-28 15:00:00 server (after EU fallback, before US fallback) => UTC+3 => 2026-10-28 12:00:00Z.
- 2026-11-01 08:30:00 server (NY 01:30 ambiguous fall-back hour) => rejected.
- 2026-11-01 09:30:00 server (NY 02:30 EST) => UTC+2 => 2026-11-01 07:30:00Z.

## Security / secrets
- Never commit `Calendar:Ingest:ApiKey` or real secrets. Use env vars / secret store / .NET user-secrets.
- `appsettings.json` / `appsettings.Development.json` contain empty placeholders only.
- Rotate key: deploy new backend secret, update MT5 bridge `InpApiKey`, restart bridge; old key stops working immediately.
- Bridge does not log API key/headers. Backend redacts sensitive headers.

## Alerting
No alerting/uptime integration is configured in this repo (`infra/monitoring` is placeholder only). UNVERIFIED beyond repo scan. Use an external uptime monitor against `GET /api/calendar/health`.
