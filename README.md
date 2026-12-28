# Tradingclub

A trading-club web platform built as a **modular monolith**. One deployable backend
and two separate web apps (customer and admin), composed of self-contained modules
that can later be extracted into separate services with minimal change.

## Stack (already in the repo)

- **Customer web app:** Angular 20 (standalone components, signals) at
  `apps/customer-web`; hosts the trading-club dashboard and economic calendar.
- **Admin web app:** Angular 20 at `apps/admin-web`; the original admin and
  operations portal.
- **Backend:** ASP.NET Core / .NET 11 minimal API at `backend` (the chosen backend
  stack — it was already scaffolded, so no new framework was introduced).
- **Design system:** shared CSS tokens in `packages/ui/styles/theme.css`
  (Tokyo Night dark / light), imported by each app's global `styles.css`.

> The two web apps are separate Angular builds that share the design tokens in
> `packages/ui`. Customer-facing dashboard and calendar code lives only in
> `apps/customer-web`; `apps/admin-web` is kept separate for the operations portal.

## Repository map

```
backend/
  Program.cs                       # composition root: wires shared + modules
  src/shared/                      # generic, cross-module code only
    Modules/                       # manifest contract, registry, entitlements, /api/modules
    Security/                      # auth middleware, ICurrentUser, policies
    Audit/                         # IAuditLog + in-memory admin audit scaffold
    Events/                        # in-process IEventBus (broker-shaped)
  src/modules/dashboard/
    DashboardModule.cs             # public module interface (the only export)
    api/customer/                  # /api/dashboard/... + customer DTOs
    api/admin/                     # /api/admin/dashboard/... + admin DTOs
    application/                   # IDashboardService + orchestration
    domain/                        # models + ports (interfaces)
    infrastructure/                # in-memory adapters + calendar ticker adapter
  src/modules/calendar/
    CalendarModule.cs              # public module surface + ICalendarQuery
    CalendarOptions.cs             # provider + ingest/staleness configuration
    api/customer/                  # /api/calendar/... + customer DTOs + validation
    api/ingest/                    # machine-to-machine /api/calendar/ingest
    application/                   # filtering, ingest, status, formatting, translations
    domain/                        # EconomicEvent + provider port
    infrastructure/                # mock feed, per-day cache, EF store, MetaQuotes provider
  src/modules/broker/                # Multi-account MT5 sync, web trading, quotes, bars, tilt check
  src/modules/ai-agent/              # Scoped bridge to isolated xmarkets-ai Python microservice
  src/modules/ScaffoldModuleCatalog.cs # product manifests for scaffold modules
  src/modules/<id>/README.md       # scaffold ownership notes
  tests/MyBackend.Tests/           # dashboard, calendar, ingest, MT5 broker, catalog and auth tests
  Migrations/                      # users + calendar + ai_tasks + mt5_* tables

tools/mt5-bridge/                  # Unified MT5 Expert Advisor (TradingClubBridge.mq5/.ex5) + README
tools/mt5-calendar-bridge/         # Separate MQL5 calendar service + setup/rotation README

apps/customer-web/src/
  app/                             # bootstrap + router entry
  styles.css                       # shared theme import + layout tokens + globals
  shell/                           # AppShell, ImmersiveLayout, BareLayout, Header, AppsMenu, Footer
  shared/                          # contracts, config, auth, http, theme, events, ui
  modules/
    registry/                      # central registry + manifest-driven routes + module access
    dashboard/                     # real dashboard module
    calendar/                      # real economic calendar module
    <id>/                          # 20 scaffold modules (manifest, page, i18n)
apps/admin-web/src/                # original admin & operations portal
packages/ui/styles/theme.css       # shared colour design tokens
```

## Architecture rules

1. **One backend, many modules.** Modules live under
   `backend/src/modules/<name>/{api/customer,api/admin,application,domain,infrastructure}`
   and `apps/customer-web/src/modules/<name>/{pages,components,hooks,api,types}`.
2. **Modules never import another module's internals.** Cross-module calls go
   through a module's public interface (its `index.ts` / `*Module.cs`) or the
   event bus. The backend `IEventBus` and the frontend `EventBus` are deliberately
   publish/subscribe shaped so they can be replaced by a message broker later.
3. **Each module owns its data.** Repositories/ports live inside the module. No
   cross-module joins or foreign keys; use schema/table prefixes when real
   persistence lands.
4. **Shared is small and generic.** Only `src/shared` may be imported by every
   module. Keep auth, config, HTTP, theming and UI primitives there.
5. **Per-module API clients.** Frontend modules call the backend through a
   module API client (`modules/<name>/api/*.client.ts`) that uses the shared
   `ApiClient` and the configured base URL (`shared/config/app-config.ts`). A
   module can later be pointed at its own service by changing its base path.
6. **Manifests drive navigation.** Each module exposes a manifest. The central
   registry builds routes and the Apps menu from those manifests — no hardcoded
   paths in the shell.


## News module

- Backend: `backend/src/modules/news/` owns schema `news` (`news_sources`, `news_items`, `news_saved_items`).
- Customer API (`CustomerOnly`, rate-limited): `GET /api/news/items?category&q&cursor&limit&lang`, `GET /api/news/categories`, `GET /api/news/new-count?since`, `GET /api/news/saved`, `PUT/DELETE /api/news/saved/{itemId}`.
- Cursor paging (newest-first), query length validation, per-user saved scope, ES title fallback to EN.
- Sync: pull-model `INewsProvider` (`Finnhub` by default, `Mock` selectable) via hosted background worker; dedupe by canonical URL SHA-256 hash. With an empty `News:Finnhub:ApiKey` the provider returns no items and logs one warning; the app and dashboard ticker keep running.
- Public contract: `INewsQuery.LatestHeadlinesAsync(count)`; dashboard ticker uses an adapter only (no news internals).
- Config placeholders (no secrets committed): `News:SyncIntervalSeconds`, `News:ShowImages`, `News:ImageHostAllowlist`, `News:MaxPageSize`. Future provider keys go in user-secrets/env only.
- Safety: plain-text titles only, http/https URL validation, no server-side image fetch (allowlisted URL stored only), no provider payloads/keys in logs.
- Frontend: `apps/customer-web/src/modules/news` (search, category tabs + Saved, infinite scroll + Load more, new-posts pill, share/save, EN/ES toggle, Analyse-with-AI event -> trading-ai route).
- Newsletter: out of scope (extension point noted in module README).

## API audiences

The backend stays a single deployable service. Each module owns its domain
(`application/`, `domain/`, `infrastructure/`) and separates HTTP audiences inside
its own `api/` folder:

```
backend/src/modules/<module>/api/
  customer/   -> /api/<module>/...        policy: CustomerOnly
  admin/      -> /api/admin/<module>/...  policy: AdminOnly
```

- Policies are defined once in `backend/src/shared/Security` and applied once at
  the `MapGroup` level, so an endpoint cannot be mapped without its audience guard.
- `CustomerOnly` requires both the `customer` role and `customer` token audience;
  `AdminOnly` requires both `admin`. The JWT carries the role and a custom
  `audience` claim; `AuthMiddleware` maps both onto `ICurrentUser`.
- Each audience has its own DTOs in its `api/customer` or `api/admin` folder.
  Endpoints never return domain entities.
- Admin endpoints that change data call the shared `IAuditLog` port
  (`backend/src/shared/Audit`); the in-memory implementation is a scaffold.
- Customer code lives only in `api/customer`; adding an admin-only capability
  never creates a top-level `admin/` or `customer/` folder.

## Adding an admin-only module

1. Create the module under `backend/src/modules/<name>/` with `application/`,
   `domain/`, `infrastructure/`, `api/customer/` and `api/admin/`.
2. Expose `<Name>Module` with `Manifest`, `Add<Name>Module(...)` and
   `Map<Name>Module(...)`; register it in `backend/Program.cs` and the
   `ModuleRegistry`.
3. In `api/admin/`, map a group such as
   `app.MapGroup("/api/admin/<name>").RequireAuthorization(AuthorizationPolicies.AdminOnly)`
   and add admin-only DTOs plus `IAuditLog` calls for data changes.
4. If the module also has customer routes, map them from `api/customer/` with
   `AuthorizationPolicies.CustomerOnly`; both audiences share the same domain code.

## Module catalogue

The customer app exposes 22 modules in this order:

```
dashboard, first-steps, journal, trading-ai, ai-agent, news, community,
telegram-access, ib-desk, loyalty, quant, zoom, events, social-trading,
calendar, tradingview, market-analysis, academy, games, trading-calculator,
optimus-prime, strategies-scanners
```

`dashboard`, `calendar`, `news`, `events`, `trading-calculator`, `broker`
(**MT5 & Trading**), `journal` (**Trading Journal**), and `ai-agent` are active
modules; the others are scaffolds, each with a frontend manifest/page/translation
file and a backend ownership README under `backend/src/modules/<id>/`. The
calculator is embed-only: the customer web app embeds TradeQuo and the backend
exposes no calculator endpoints. The calendar exposes the public `ICalendarQuery`
contract, and the dashboard consumes it through its own `ICalendarTickerProvider`
port. `trading-ai`, `quant`, `tradingview` and `games` use the immersive layout.

- `/connect-mt5` — generate per-account `tc_mt5_...` API keys and download `TradingClubBridge.ex5`.
- `/broker` — multi-account MT5 switcher, live Bid/Ask/Spread quotes, web order ticket (market &
  pending limit/stop orders, modify SL/TP, full/partial close, cancel pending), command audit log,
  pre-trade tilt risk warning, account editing (nickname, max lot cap, rotate key, disconnect), and
  AI Trade Review / AI Copilot.
- `/journal` — active MT5 account's paired closed round-trip trades, KPIs (PnL, win rate, profit
  factor, SL discipline), symbol filter, tilt banner, and **Analyze with AI Coach**.
- Admin portal (`http://localhost:4300`): **Brokers** shows live connected MT5 accounts from
  PostgreSQL; **AI Ops** shows live `xmarkets-ai` health, token/cost telemetry, recent tasks, and
  the global Redis kill switch.

## Module manifest

```ts
// apps/customer-web/src/modules/dashboard/dashboard.manifest.ts
export const DASHBOARD_MANIFEST: ModuleManifest = {
  id: 'dashboard',
  route: '/dashboard',
  nameKey: 'module.dashboard.name',
  descriptionKey: 'module.dashboard.description',
  icon: 'dashboard',
  layout: 'app-shell', // or 'app-shell-immersive' | 'bare'
  order: 1,
  enabled: true,
  // entitlement: 'telegram-access',
  // permissions: ['ib-desk.access'],
};
```

`layout` chooses the shell:

| Layout | Chrome |
| ------ | ------ |
| `app-shell` | Sticky header, centered max-width content, footer |
| `app-shell-immersive` | Sticky header only, full-bleed content, no footer |
| `bare` | No shell chrome |

The backend mirrors this contract in
`backend/src/shared/Modules/ModuleManifest.cs`. `ScaffoldModuleCatalog` registers
the scaffold manifests; `Program.cs` composes them with the dashboard and
calendar manifests into one `ModuleRegistry`. `GET /api/modules` returns the enabled modules in
manifest order, with a per-user `state`:

```json
{
  "id": "telegram-access",
  "nameKey": "module.telegram-access.name",
  "layout": "app-shell",
  "order": 8,
  "entitlement": "telegram-access",
  "state": "locked",
  "reason": "upgrade-required"
}
```

Entitlements and permissions are checked server-side through
`IEntitlementProvider` and `IPermissionProvider`; the in-memory demo locks
`telegram-access` and grants everything else. `reason` is
`upgrade-required` for entitlement locks and `permission-required` for
missing module permissions. The Apps menu uses the same response to show locked
cards and the upgrade dialog, but the API remains the source of truth.

## Add a new module

Backend:
1. Create `backend/src/modules/<name>/` with `domain`, `application`,
   `infrastructure`, and `api/customer` + `api/admin` folders (use the audience
   policies and per-audience DTO rules above). Keep integration calls behind
   ports in `infrastructure`.
2. Expose a `<Name>Module` static class with `Manifest`, `Add<Name>Module(...)`
   and `Map<Name>Module(...)` — this is the module's only public surface.
3. Register it in `backend/Program.cs`: `Add<Name>Module()` and add its manifest
   to the `ModuleRegistry`. Until behaviour exists, register the manifest in
   `ScaffoldModuleCatalog` and keep the folder as an ownership README.

Frontend:
1. Create `apps/customer-web/src/modules/<name>/` with `pages`, `components`,
   `hooks`, `api`, `types`, plus a manifest and per-module translation file.
2. Add `<name>.manifest.ts` and an `index.ts` exporting a `ModuleRegistration`
   (`manifest` + lazy `loadComponent`). Set `order`; choose `layout`,
   `entitlement` and `permissions` from the manifest contract.
3. Add the registration to `MODULE_REGISTRATIONS` in
   `modules/registry/module-registry.ts` and its translations to
   `modules/registry/module-translations.ts`. Routes and the Apps menu update
   automatically; no shell/router changes are needed.

Keep modules from importing each other directly; publish/subscribe via the event
bus or depend on the other module's public interface only.

## Running locally

### One command (single terminal — no extra windows)

From the `Tradingclub` root:

```powershell
# Runs backend (:5280), customer-web (:4200), and admin-web (:4300)
# with color-coded logs in this same terminal (Ctrl+C stops all 3)
npm start
# (or: npm run dev)
```

| Service | Prefix | URL |
| --- | --- | --- |
| Backend (.NET 11) | `[backend]` | `http://localhost:5280` |
| Customer web (Angular 20) | `[customer]` | `http://localhost:4200` |
| Admin web (Angular 20) | `[admin]` | `http://localhost:4300` |

Both Angular apps proxy `/api` → `http://localhost:5280` via their `proxy.conf.json`.

Optional background mode with PM2:

```powershell
npm run start:pm2
npm run status
npm run logs
npm run restart
npm run stop
npm run delete
```

First-time install for all apps:

```powershell
npm run install:all
```

### Individual terminals (optional)

```powershell
# 1) Backend (http profile -> http://localhost:5280)
npm run start:backend

# 2) Customer web app (http://localhost:4200)
npm run start:customer

# 3) Admin web app (http://localhost:4300)
npm run start:admin
```

The customer dev server uses `apps/customer-web/proxy.conf.json`, so the browser
calls `/api/...` and Angular forwards it to the backend. The shared auth
interceptor attaches the JWT as `Authorization: Bearer ...`; the backend JWT
middleware validates it and `AuthMiddleware` (in `shared/Security`) populates
`ICurrentUser` from the claims. `401` responses outside the auth endpoints clear
the stored session.

The committed provider defaults are the real ones: `Calendar:Provider=MetaQuotes`
and `News:Provider=Finnhub`. Without keys, the news feed and calendar are
**empty by design**: Finnhub returns no items and logs one warning until
`News:Finnhub:ApiKey` is set, and the calendar only shows events ingested by the
MT5 bridge. To use the built-in sample data locally, select the mock providers in
user-secrets (or environment variables):

```powershell
dotnet user-secrets --project backend set "Calendar:Provider" "Mock"
dotnet user-secrets --project backend set "News:Provider" "Mock"
```

Set `News:Finnhub:ApiKey` and `Calendar:Ingest:ApiKey` the same way for the real
feeds. `Development` and `Testing` are exempt from the startup guard, so `Mock`
remains selectable there.

`/api/dashboard/*` and `/api/modules` use the `CustomerOnly` policy, so a token
with the admin role/audience is rejected with `403 Forbidden`. Admin routes live
under `/api/admin/<module>/...` behind `AdminOnly`; both audiences are guarded at
their module's route-group level.

### Dashboard API

| Method | Route                        | Purpose                                  |
| ------ | ---------------------------- | ---------------------------------------- |
| GET    | `/api/modules`               | User-specific enabled modules + lock state |
| GET    | `/api/dashboard/summary`     | Greeting + broker verification status    |
| GET    | `/api/dashboard/ticker`      | News headlines + economic calendar        |
| GET    | `/api/dashboard/feed`        | What's-new feed (validated pagination)   |
| GET    | `/api/dashboard/events/upcoming` | Upcoming club events                  |

News, feed, events, broker status and the calendar ticker sit behind dashboard
ports in `domain/Ports` with adapters in `infrastructure`, so real providers can
be plugged in without touching the endpoints or service. The dashboard's
`CalendarQueryTickerProvider` calls the calendar module's public `ICalendarQuery`
contract; the dashboard never imports the calendar module's application, domain
or infrastructure internals.

### Calendar API

All routes live under `/api/calendar` and inherit `CustomerOnly` from the route
group. Requests are validated (range order, 14-day maximum, impact enum, currency,
language and IANA time zone) and responses never expose domain entities.

| Method | Route | Purpose |
| ------ | ----- | ------- |
| GET | `/api/calendar/events?from&to&impact&currency&lang` | Events in a range (max 14 days), filtered by impact/currency. Timestamps are UTC ISO. |
| GET | `/api/calendar/days?from&to&tz` | Per-day low/medium/high counts, bucketed in the supplied time zone. |
| GET | `/api/calendar/next-high-impact` | Next upcoming high-impact event, or `null`. |
| GET | `/api/calendar/status` | `{ lastReceivedUtc, stale }` for the live MetaQuotes feed. |

The calendar has two providers selected by `Calendar:Provider`:

- `MetaQuotes` (default) reads events persisted from the MT5 bridge. Revision handling is
  idempotent per `(sourceEventId, sourceValueId)`; changed existing values publish
  `calendar.eventUpdated` on the shared event bus, and `/api/calendar/status`
  reports stale data when no accepted ingest is newer than
  `Calendar:StaleAfterMinutes` (default 180). The customer calendar shows a small
  notice when the feed is stale. An empty event table is a normal state: events
  are empty, day counts are zero and status is stale until the bridge ingests.
- `Mock` uses the in-memory deterministic feed. It is relative to
  today, so the current and next week always contain AUD, CAD, CHF, CNY, EUR, GBP,
  JPY, USD and GLOBAL events with mixed impacts, forecasts, previous readings and
  some actuals. Status always reports `stale: false`.

Values from MetaQuotes are stored as real numbers. The API formats them on read
using the event's `digits`, multiplier (`K`/`M`/`B`/`T` display suffix) and unit
(`%`, `USD`, hours), so the frontend contract is unchanged. MQL5 importance
`none` maps to `low` via the documented `CalendarImpactMapper.MapNoneToLow`
constant. Missing Spanish titles fall back to a small in-repo English-to-Spanish
dictionary, then to English.

### Connect MetaTrader 5 (Accounts, Web Trading, Journal & AI Coach)

> Detailed EA reference and MetaEditor compile instructions live in
> [tools/mt5-bridge/README.md](tools/mt5-bridge/README.md). Economic calendar
> ingestion remains separate in `tools/mt5-calendar-bridge/`.

1. **Start the services**
   - From `Tradingclub/`, run `npm start` (backend `:5280`, customer-web `:4200`, admin-web `:4300`).
   - Start `xmarkets-ai` (`docker compose -f docker-compose.ai-only.yml up -d` inside `xmarkets-ai/`) if you want AI Trade Review / AI Coach / AI Market Outlook (`http://localhost:8080/internal/v1/health/ready`).
2. **Generate a pairing API key**
   - Open `http://localhost:4200` → log in as a customer → go to **`/connect-mt5`**.
   - Enter a nickname (e.g. `Demo Scalping`) and click **Generate API Key**.
   - Copy the one-time **`tc_mt5_...`** key (it is stored only as a SHA-256 hash) and click **Download TradingClubBridge.ex5** (or copy `tools/mt5-bridge/TradingClubBridge.ex5`).
3. **Install the EA in MetaTrader 5**
   - In MT5: **File → Open Data Folder → `MQL5\Experts\`**, paste `TradingClubBridge.ex5`, then right-click **Expert Advisors → Refresh** in the Navigator panel.
4. **Enable Algo Trading & WebRequest**
   - Click **Algo Trading** on the top MT5 toolbar (green icon).
   - Open **Tools → Options → Expert Advisors** (labeled **Experts** in newer MT5 builds) → check **Allow WebRequest for listed URL** → add `http://127.0.0.1:5280` (no trailing slash).
5. **Attach the EA to a chart**
   - Drag **TradingClubBridge** from **Navigator → Expert Advisors** onto any chart (e.g. `EURUSD H1`).
   - On **Common**: check **Allow Algo Trading**.
   - On **Inputs**:
     - `InpApiBaseUrl` = `http://127.0.0.1:5280`
     - `InpApiKey` = your copied `tc_mt5_...` key
     - Leave `InpSyncMarketBars = true`, `InpBarsSyncSeconds = 60`, and `InpWatchlistSymbols = XAUUSD,EURUSD,GBPUSD,USDJPY,BTCUSD` (default) to sync real quotes and H1 bars for the Order Ticket and AI regime engine.
   - Click **OK**. Within ~5–15 seconds the header switcher turns green (**Running**) showing your account login, broker server, balance, and equity.
6. **Trade & Analyze**
   - Open **`/broker`** for live Bid/Ask quotes, market & pending orders, open positions, pending order cancellation, recent command log, pre-trade tilt warnings, and account settings (nickname, max lot cap, rotate key, disconnect).
   - Open **`/journal`** for paired closed trades, KPIs, and **Analyze with AI Coach**.
   - Open Admin **`http://localhost:4300`** → **Brokers** and **AI Ops** to monitor connected terminals and AI runs.

**Troubleshooting MT5 connection**
- **WebRequest error `5203` / `4014` in Experts tab:** `http://127.0.0.1:5280` is missing from **Allow WebRequest for listed URL** (check there is no trailing slash and use `127.0.0.1`, matching `InpApiBaseUrl`).
- **HTTP `401` / `403`:** invalid or revoked `tc_mt5_...` key — rotate or regenerate on `/connect-mt5` / `/broker → Accounts` and update `InpApiKey`.
- **Status stuck on `Waiting` / `Offline`:** confirm the backend is running on `:5280`, the chart has the blue/green EA icon, and MT5 **Experts** log has no connection errors.
- **Orders blocked (`Algo Trading disabled`):** enable the toolbar **Algo Trading** button, tick **Allow Algo Trading** in EA Common settings, and verify your broker allows automated trading on that account (`ACCOUNT_TRADE_EXPERT`).

### MetaQuotes calendar feed

The bridge is the MQL5 service in `tools/mt5-calendar-bridge/`; see its README for
MetaTrader Data Folder installation, WebRequest URL allow-listing, polling and
key-rotation steps. The backend ingest endpoint is machine-only:

```text
POST /api/calendar/ingest
X-Calendar-Api-Key: <Calendar:Ingest:ApiKey>

{ "lastChangeId": 123, "events": [ ... ] }
```

- A missing/wrong key returns `401`; a customer or admin JWT is rejected with
  `403`; successful requests return counts (`inserted`, `updated`, `unchanged`,
  `rejected`) plus per-item validation errors.
- The key is compared as a fixed-time SHA-256 digest and is never logged. Batches
  are capped by `Calendar:Ingest:MaxBatchSize` (default 1000), rate-limited per
  client, and every field is validated (ids, UTC instant window, country,
  currency, title, impact, multiplier, digits, values).
- Empty batches still update the last-received timestamp, so the bridge's
  heartbeat keeps the status fresh.
- `Calendar:Ingest:ApiKey` must be supplied by configuration or an environment
  variable such as `Calendar__Ingest__ApiKey`. The committed default is empty;
  use user-secrets or environment variables for the real value.

## Production and Staging configuration

Outside `Development` and `Testing`, the backend runs a startup guard
(`backend/Startup/StartupConfigurationGuard.cs`) and refuses to start when:

- any module provider setting is `Mock` or empty. This covers `Calendar:Provider`,
  `News:Provider` and any other `<Module>:Provider` key.
- a required setting is empty: `ConnectionStrings:DefaultConnection`,
  `Calendar:Ingest:ApiKey`, `News:Finnhub:ApiKey`.
- a known placeholder is still set: a connection string containing
  `Password=password` or `YOUR_`, an empty `Jwt:Key` or one containing
  `CHANGE_ME`, or `SeedAdmin:Password` left at the committed default.

The error names every offending setting; setting values are never printed.
`Development` and `Testing` are exempt from the guard, so `Mock` remains
selectable there.

A production (or staging) deployment must set exactly:

| Setting | Required value |
| ------- | -------------- |
| `ASPNETCORE_ENVIRONMENT` (or `DOTNET_ENVIRONMENT`) | `Production` or `Staging` |
| `ConnectionStrings:DefaultConnection` | PostgreSQL connection string |
| `Calendar:Provider` | `MetaQuotes` (any non-`Mock` provider) |
| `News:Provider` | `Finnhub` (any non-`Mock` provider) |
| `Calendar:Ingest:ApiKey` | dedicated MT5 bridge credential |
| `News:Finnhub:ApiKey` | Finnhub API key |
| `Jwt:Key` | a real signing key, not a `CHANGE_ME` placeholder |
| `SeedAdmin:Password` | a non-default value (validated by the guard) |

The seed admin user is never created in `Production` (see
`backend/Startup/SeedAdminPolicy.cs`); `Staging` and `Development` still seed when
the configured email does not already exist.

In environment variables the same keys use `__` as the separator, e.g.
`ConnectionStrings__DefaultConnection`, `Calendar__Provider` and
`News__Finnhub__ApiKey`.

## Tests

```powershell
dotnet test backend/tests/MyBackend.Tests/MyBackend.Tests.csproj

# Customer web build + unit tests
cd apps/customer-web
npm run build
npm test

# Admin web build (restored portal)
cd apps/admin-web
npm run build
```

Backend covers `DashboardService` (greeting/first-name derivation, broker status,
event publication, ticker composition, pagination clamping, event take limits)
and `CalendarService` (impact/currency filtering, UTC ordering, time-zone day
bucketing, next high-impact selection and null handling). Calendar ingest tests
cover API-key/JWT separation, batch limits, idempotent upserts and revisions,
impact mapping, value formatting, UTC offset normalization, stale status and the
provider switch. `CalendarApiTests`
covers `401`/`403`, range and enum validation, invalid time zones, filtered UTC
timestamps, 14 day counts and the next high-impact object. `ModuleCatalogTests`
covers manifest ordering, the demo entitlement lock, permission locks and
available/locked catalog output. `CurrentUserTests` covers role/audience defaults,
and `ApiAuthorizationTests` verifies that missing tokens get `401`, admin tokens
get `403` on customer routes, and customer tokens get `403` on `/api/admin/...`
routes. It also checks that `/api/modules` returns all 22 modules and marks
`telegram-access` locked for the demo customer.

Frontend specs cover the calendar date strip (weekday/date alignment across month
and year boundaries, local week start, DST-aware day ranges), countdown formatting
and minute bucketing, currency ordering, impact/currency filtering, actual vs
forecast highlighting, and the facade's loading, empty and error states.

## Responsive and i18n

The app is mobile-first. Layout is built with CSS grid/flexbox, fluid `clamp()`
type and spacing, and dynamic viewport units (`dvh`). Content is capped by
`--shell-max-width` (1280px) so ultrawide screens do not stretch. Safe-area
insets (`env(safe-area-inset-*)`) are applied to the header, shell, footer and
floating chat button, and horizontal overflow is clipped globally.

Breakpoints (also exposed as `--bp-*` tokens in `apps/customer-web/src/styles.css`):

| Token | Width | Notes |
| ----- | ----- | ----- |
| `--bp-xs` | 360px | Small phones (also checked at 320px) |
| `--bp-sm` | 480px | Large phones |
| `--bp-md` | 768px | Tablets portrait; header collapses to logo + hamburger; Apps menu becomes a full-screen drawer with a 1-column grid, search, language, theme, notifications and logout |
| `--bp-lg` | 1024px | Tablets landscape / small laptops; hero+feed stack, events drop to 2 columns |
| `--bp-xl` | 1280px | Desktops (content max-width) |
| `--bp-2xl` | 1536px | Ultrawide (content stays capped) |

> CSS custom properties cannot be used inside `@media` queries, so the breakpoint
> tokens are documented in `styles.css` and used as literal values in media
> queries.

Internationalisation lives in `apps/customer-web/src/shared/i18n/`. Every module
ships its own English translation file which is registered in
`app/app.config.ts`; no visible string is hardcoded in templates. The UI ships in
English only, but the language selector, `<html lang dir>` updates and CSS
logical properties (`margin-inline`, `padding-inline`, `inset-inline`) remain
wired so additional languages can be added without touching templates. The
browser title is translated through `I18nTitleStrategy`.

The calendar also has a local EN/ES content-language toggle for event titles and
calendar labels. It defaults to the app language (English today) and is separate
from the app-level UI language; every calendar string lives in the module's EN/ES
dictionary.

Additional-requirement assumptions:

- The UI ships English only; module dictionaries and logical-property layout keep
  the door open for additional languages.
- Feature cards are static shortcuts, so they have no async loading state.
- The broker banner is derived from the dashboard summary section, so it shares
  that section's loading/error/retry state.
- Calendar currency flags are emoji; codes without a mapping fall back to a
  neutral globe glyph, and `GLOBAL` uses a globe.
- Calendar days are generated from civil dates (UTC-noon math) so weekday labels
  always match the real date. The visible range is today plus the next 13 days
  (14 tiles); the date strip scrolls and is keyboard navigable.
- Actual highlighting uses the provider outcome flag (`positive` or `negative`);
  it never compares actual and forecast numerically.

### Visual / responsive test notes

Check each width (320, 360, 480, 768, 1024, 1280, 1536+):

- No horizontal scroll anywhere (`document.documentElement.scrollWidth` equals
  the viewport width); the chat button never overlaps content or the safe area.
- Header stays sticky; on ≤768px it is logo + hamburger and the Apps drawer is
  full-screen with a searchable grid and the mobile-only actions. The Apps grid
  is 4 columns on desktop, 2 on tablet and 1 on mobile; locked cards show an
  amber `LOCKED` badge and open the upgrade dialog instead of navigating.
- Ticker keeps two rows, shrinks on mobile, and pauses on hover, focus and touch.
- Broker banner stacks with a full-width CTA on narrow screens.
- Hero + What's new sit side by side on desktop and stack at ≤1024px; the globe
  becomes a low-opacity background on mobile.
- Upcoming events are 3 columns on desktop, 2 on tablet and a horizontal
  scroll-snap carousel on mobile; feature cards are 3 → 2 → 1.
- Footer columns stack and links wrap; notification badge caps at `9+`; the
  What's new feed has a thin styled scrollbar and a visible focus ring.
- Every dashboard section independently shows a skeleton, an empty state and an
  error state with retry.
- The calendar fits a single 880px column; the date strip scrolls horizontally
  with edge arrows (disabled at the ends) and the event list is an internal
  scroll area with sticky day headings. The floating AI button sits bottom-start
  and never overlaps the bottom-end chat button or safe-area insets.
- Calendar chips and day tiles keep 44px touch targets; the countdown has a
  coarse polite live region and pauses when the tab is hidden.
- Respect `prefers-reduced-motion` (marquee/shimmer stop) and
  `prefers-color-scheme` (initial theme when no stored preference).
