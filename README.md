# Tradingclub

A trading-club web platform built as a **modular monolith**. One deployable backend
and two separate web apps (customer and admin), composed of self-contained modules
that can later be extracted into separate services with minimal change.

## Stack (already in the repo)

- **Customer web app:** Angular 20 (standalone components, signals) at
  `apps/customer-web`; hosts the trading-club dashboard.
- **Admin web app:** Angular 20 at `apps/admin-web`; the original admin and
  operations portal.
- **Backend:** ASP.NET Core / .NET 11 minimal API at `backend` (the chosen backend
  stack — it was already scaffolded, so no new framework was introduced).
- **Design system:** shared CSS tokens in `packages/ui/styles/theme.css`
  (Tokyo Night dark / light), imported by each app's global `styles.css`.

> The two web apps are separate Angular builds that share the design tokens in
> `packages/ui`. Customer-facing dashboard code lives only in `apps/customer-web`;
> `apps/admin-web` is kept separate for the operations portal.

## Repository map

```
backend/
  Program.cs                       # composition root: wires shared + modules
  src/shared/                      # generic, cross-module code only
    Modules/                       # manifest contract, registry, /api/modules
    Security/                      # auth middleware, ICurrentUser, policies
    Audit/                         # IAuditLog + in-memory admin audit scaffold
    Events/                        # in-process IEventBus (broker-shaped)
  src/modules/dashboard/
    DashboardModule.cs             # public module interface (the only export)
    api/customer/                  # /api/dashboard/... + customer DTOs
    api/admin/                     # /api/admin/dashboard/... + admin DTOs
    application/                   # IDashboardService + orchestration
    domain/                        # models + ports (interfaces)
    infrastructure/                # in-memory adapters behind the ports
  tests/MyBackend.Tests/           # dashboard service-layer tests

apps/customer-web/src/
  app/                             # bootstrap + router entry
  styles.css                       # shared theme import + layout tokens + globals
  shell/                           # AppShell, BareLayout, Header, AppsMenu, Footer
  shared/                          # contracts, config, auth, http, theme, events, ui
  modules/
    registry/                      # central registry + manifest-driven routes
    dashboard/                     # manifest, pages, components, hooks, api, types
    trading-ai|calendar|journal|broker/   # tiny scaffold modules (link targets)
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
  `AdminOnly` requires both `admin`. The demo middleware reads them from
  `X-User-Role` / `X-User-Audience`.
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

## Module manifest

```ts
// apps/customer-web/src/modules/dashboard/dashboard.manifest.ts
export const DASHBOARD_MANIFEST: ModuleManifest = {
  id: 'dashboard',
  name: 'Dashboard',
  icon: 'dashboard',
  route: '/dashboard',
  layout: 'app-shell', // or 'bare'
  requiredPermissions: [],
  enabled: true,
  description: 'News, calendar and your day at a glance.',
};
```

`layout` chooses the shell: `app-shell` gets the Header/Footer/chat chrome,
`bare` renders only the module content. The backend mirrors this contract in
`backend/src/shared/Modules/ModuleManifest.cs` and serves enabled manifests from
`GET /api/modules` for the Apps menu.

## Add a new module

Backend:
1. Create `backend/src/modules/<name>/` with `domain`, `application`,
   `infrastructure`, and `api/customer` + `api/admin` folders (use the audience
   policies and per-audience DTO rules above).
2. Expose a `<Name>Module` static class with `Manifest`, `Add<Name>Module(...)`
   and `Map<Name>Module(...)` — this is the module's only public surface.
3. Register it in `backend/Program.cs`: `Add<Name>Module()` and add its manifest
   to the `ModuleRegistry`.

Frontend:
1. Create `apps/customer-web/src/modules/<name>/` with `pages`, `components`,
   `hooks`, `api`, `types`.
2. Add `<name>.manifest.ts` and an `index.ts` exporting a `ModuleRegistration`
   (`manifest` + lazy `loadComponent`).
3. Add the registration to `MODULE_REGISTRATIONS` in
   `modules/registry/module-registry.ts`. Routes and the Apps menu update
   automatically.

Keep modules from importing each other directly; publish/subscribe via the event
bus or depend on the other module's public interface only.

## Running locally

```powershell
# 1) Backend (http profile -> http://localhost:5280)
dotnet run --project backend --launch-profile http

# 2) Customer web app (proxies /api -> http://localhost:5280 via proxy.conf.json)
cd apps/customer-web
npm install
npm start          # http://localhost:4200

# 3) Admin web app (optional, separate terminal)
cd apps/admin-web
npm install
npm start -- --port 4201   # http://localhost:4201
```

The customer dev server uses `apps/customer-web/proxy.conf.json`, so the browser
calls `/api/...` and Angular forwards it to the backend. The demo auth interceptor
adds `X-User-Id`, `X-User-Name`, `X-User-Role: customer` and
`X-User-Audience: customer` headers; the backend auth middleware (in `shared/`)
populates `ICurrentUser`.

`/api/dashboard/*` and `/api/modules` use the `CustomerOnly` policy, so a token
with the admin role/audience is rejected with `403 Forbidden`. Admin routes live
under `/api/admin/<module>/...` behind `AdminOnly`; both audiences are guarded at
their module's route-group level.

### Dashboard API

| Method | Route                        | Purpose                                  |
| ------ | ---------------------------- | ---------------------------------------- |
| GET    | `/api/modules`               | Enabled manifests for the Apps menu      |
| GET    | `/api/dashboard/summary`     | Greeting + broker verification status    |
| GET    | `/api/dashboard/ticker`      | News headlines + economic calendar        |
| GET    | `/api/dashboard/feed`        | What's-new feed (validated pagination)   |
| GET    | `/api/dashboard/events/upcoming` | Upcoming club events                  |

News, calendar, feed, events and broker status sit behind ports in
`domain/Ports` with in-memory adapters in `infrastructure`, so real providers or
other modules can be plugged in without touching the endpoints or service.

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

Covers `DashboardService`: greeting/first-name derivation, broker status,
event publication, ticker composition, pagination clamping and event take limits.
`CurrentUserTests` covers role/audience defaults, and `ApiAuthorizationTests`
verifies that missing tokens get `401`, admin tokens get `403` on customer routes,
and customer tokens get `403` on `/api/admin/...` routes.

## Responsive, RTL and i18n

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
| `--bp-md` | 768px | Tablets portrait; header collapses to logo + hamburger; Apps menu becomes a full-screen drawer with search, language, theme, notifications and logout |
| `--bp-lg` | 1024px | Tablets landscape / small laptops; hero+feed stack, events drop to 2 columns |
| `--bp-xl` | 1280px | Desktops (content max-width) |
| `--bp-2xl` | 1536px | Ultrawide (content stays capped) |

> CSS custom properties cannot be used inside `@media` queries, so the breakpoint
> tokens are documented in `styles.css` and used as literal values in media
> queries.

Internationalisation lives in `apps/customer-web/src/shared/i18n/`. Every module
ships its own translation file (English + Arabic) which is registered in
`app/app.config.ts`; no visible string is hardcoded in templates. Switching
language sets `<html lang dir>` and the layout flips via CSS logical properties
(`margin-inline`, `padding-inline`, `inset-inline`), mirrored directional icons,
and RTL-aware marquee/hero artwork. The browser title is translated through
`I18nTitleStrategy`.

Additional-requirement assumptions:

- English and Arabic ship so RTL is a real, testable mode (not a mock).
- Feature cards are static shortcuts, so they have no async loading state.
- The broker banner is derived from the dashboard summary section, so it shares
  that section's loading/error/retry state.
- The calendar ticker uses emoji currency flags; codes without a mapping fall
  back to a neutral globe glyph.

### Visual / responsive test notes

Check each width (320, 360, 480, 768, 1024, 1280, 1536+) in both LTR and RTL:

- No horizontal scroll anywhere (`document.documentElement.scrollWidth` equals
  the viewport width); the chat button never overlaps content or the safe area.
- Header stays sticky; on ≤768px it is logo + hamburger and the Apps drawer is
  full-screen with a searchable grid and the mobile-only actions.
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
- Respect `prefers-reduced-motion` (marquee/shimmer stop) and
  `prefers-color-scheme` (initial theme when no stored preference).
