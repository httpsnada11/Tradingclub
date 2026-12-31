# Tradingclub E2E tests (Playwright)

End-to-end tests for `customer-web` and `admin-web`, organised per module.

## Prerequisites

- Windows PowerShell
- Node.js and npm
- .NET SDK
- Docker Desktop (recommended) **or** a local PostgreSQL server
- Google Chrome is useful for media playback, but Stage A does not need it

## First-time setup

From `C:\Tradingclub`:

```powershell
npm install
npm --prefix apps/customer-web install
npm --prefix apps/admin-web install
dotnet restore backend/MyBackend.csproj

Copy-Item e2e/.env.example e2e/.env

npx playwright install
```

`e2e/.env` contains **test-only** secrets. Never copy real development or production keys into it.

`E2E_BROWSER_CHANNEL` controls the browser: `chrome` uses installed Chrome locally; `chromium` uses Playwright's bundled browser (used by the manual CI workflow).

## Start the E2E database

Docker is used automatically when available:

```powershell
npm run e2e:db:up
```

Reset it to a clean database before a run:

```powershell
npm run e2e:db:reset
```

Stop it:

```powershell
npm run e2e:db:down
```

The database name must end with `_e2e` (default `tradingclub_e2e`). The database script, backend wrapper and Playwright global setup all refuse to continue otherwise, so the development database cannot be touched.

### Using local PostgreSQL instead of Docker

Create a dedicated E2E role once (run as a PostgreSQL superuser):

```powershell
$env:PGPASSWORD="your-postgres-password"
psql -h localhost -p 5432 -U postgres -d postgres -c "CREATE ROLE tradingclub_e2e LOGIN PASSWORD 'e2e' CREATEDB;"
Remove-Item Env:PGPASSWORD
```

Set these values in `e2e/.env`, start your local PostgreSQL, then run the same db scripts:

```dotenv
E2E_USE_LOCAL_DB=1
E2E_DB_HOST=localhost
E2E_DB_PORT=5432
E2E_DB_NAME=tradingclub_e2e
E2E_DB_USER=postgres
E2E_DB_PASSWORD=your-local-password
```

`npm run e2e:db:up` creates `tradingclub_e2e` if needed; `e2e:db:reset` drops and recreates only that database.

## Run the tests

```powershell
npm run e2e
```

Useful variants:

```powershell
npm run e2e:ui
npm run e2e:headed
npm run e2e:customer
npm run e2e:admin
npm run e2e:auth
npm run e2e:module -- customer-web/calendar
```

Playwright starts the backend and both Angular dev servers automatically. To reuse already-running servers, set `E2E_REUSE_SERVERS=1` in `e2e/.env`; those servers must point at the E2E database.

A manual GitHub Actions workflow exists at `.github/workflows/e2e.yml`. It only runs via `workflow_dispatch` and uses a Postgres service container plus Playwright's bundled Chromium.

## What the backend wrapper does

`e2e/scripts/start-backend.ps1`:

- loads `e2e/.env`
- refuses to start unless the connection string database ends with `_e2e`
- runs the backend in `Development` so migrations apply only to that database
- configures LocalDisk Academy video storage under `e2e/.artifacts/academy-media`
- uses test-only JWT, playback and seeded-admin values
- disables external Academy seed data and uses the Mock calendar provider

## Artifacts

Ignored by git:

- `e2e/.artifacts/` (Academy uploads and local media)
- `e2e/test-results/`
- `e2e/playwright-report/`
- `e2e/blob-report/`

Traces, screenshots and videos are kept on failure.

## Media fixture

`e2e/fixtures/media/tiny.webm` is a 2-second VP8 clip used by the Academy upload journey. It was generated with:

```powershell
ffmpeg -y -f lavfi -i "color=c=0x1b2a41:s=160x90:d=2:r=15" -c:v libvpx -b:v 50k -an e2e/fixtures/media/tiny.webm
```

ffmpeg is only needed to regenerate it; the committed file is enough to run the tests.
