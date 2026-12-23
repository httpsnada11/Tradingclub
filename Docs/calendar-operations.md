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
- `Calendar__ServerTimeZone=<IANA/Windows timezone ID for broker server>` (required in Production/Staging when provider is MetaQuotes; no default assumed)
- `Calendar__StaleAfterMinutes=15` (default; configurable)
- `ConnectionStrings__DefaultConnection`, `Jwt__Key`, `SeedAdmin__Password`, `News__Finnhub__ApiKey` as required by startup guard

Startup guard behavior:
- Production/Staging: fails startup with a clear message when `Calendar:Provider` is `MetaQuotes` and `Calendar:Ingest:ApiKey` is missing/empty.
- Production/Staging: fails startup when `Calendar:Provider` is `MetaQuotes` and `Calendar:ServerTimeZone` is missing/invalid.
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

## DST / broker server-time conversion (Option B, partially blocked)
Problem (real): the bridge previously derived UTC using the *current* server offset (`TimeTradeServer()-TimeGMT()`) at send time. Broker server DST changes mean event-time offset can differ from send-time offset.

Example:
- Broker server is UTC+2 in winter and UTC+3 in summer (example only, NOT assumed).
- Event scheduled at server local `2026-07-10 10:00:00` (summer, true offset +3) => correct UTC `07:00:00Z`.
- If ingested in winter while bridge computes current offset +2, naive conversion yields `08:00:00Z` (shifted +1 hour). Opposite direction happens for winter events ingested in summer. History sent across a DST transition can be shifted.

Current implementation (safe plumbing, rule-configurable):
- Bridge sends `startsAtServer` (raw server-local wall time), `serverGmtOffsetSecondsAtSend` (rounded to nearest 15 minutes to absorb PC clock drift), and still sends `startsAtUtc` for backward compatibility.
- Backend converts `startsAtServer` -> UTC using configured `Calendar:ServerTimeZone` at the **event's own time** (DST rule). It also sanity-checks the sent offset against the rule offset at event time (1h tolerance).
- If `startsAtServer` is provided but `Calendar:ServerTimeZone` is missing/invalid, ingest rejects the item and Production/Staging startup fails loudly (no silent fallback to current-offset behavior).
- If `startsAtServer` is absent (older bridge payload), backend uses the provided `startsAtUtc` (legacy behavior).

How to find the real broker server DST rule (do NOT guess; UNVERIFIED by code):
- Broker/server contract specification or symbol/calendar server-time docs (authoritative source).
- Broker support confirmation (ask for "economic calendar / server timezone and DST rule").
- Observe `TimeTradeServer()` vs UTC around known DST change dates on the live terminal.
- Compare a few known UTC event times (official source) with MT5 terminal-displayed server times before/after DST.

BLOCKED until operator provides:
- The authoritative broker server timezone/DST rule source (URL/doc/ticket/support answer).
- The exact timezone rule value to configure as `Calendar:ServerTimeZone` (IANA ID preferred, e.g. a region ID; Windows ID acceptable). 
- Confirmation of DST transition dates/offsets for that broker (at least one winter and one summer example).

Once provided: set `Calendar:ServerTimeZone` in env/secret config, deploy, restart backend, then restart bridge so it sends `startsAtServer` fields. Do not hardcode broker rules in code.

## Security / secrets
- Never commit `Calendar:Ingest:ApiKey` or real secrets. Use env vars / secret store / .NET user-secrets.
- `appsettings.json` / `appsettings.Development.json` contain empty placeholders only.
- Rotate key: deploy new backend secret, update MT5 bridge `InpApiKey`, restart bridge; old key stops working immediately.
- Bridge does not log API key/headers. Backend redacts sensitive headers.

## Alerting
No alerting/uptime integration is configured in this repo (`infra/monitoring` is placeholder only). UNVERIFIED beyond repo scan. Use an external uptime monitor against `GET /api/calendar/health`.
