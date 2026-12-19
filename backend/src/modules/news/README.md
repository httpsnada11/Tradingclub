# News module

Owns curated market/news feed items, source metadata, and per-user saved items.

## Ownership
- Tables (schema `news`): `news_sources`, `news_items`, `news_saved_items`.
- No cross-module table access. Other modules use `INewsQuery` only.

## Backend
- `api/customer`: `/api/news/items`, `/categories`, `/new-count`, `/saved` (GET/PUT/DELETE). CustomerOnly + rate limited.
- `api/admin`: stub only (see `api/admin/README.md`).
- `application`: feed/query/save use cases, URL canonicalization + hash dedupe, sync service.
- `domain`: `NewsSource`, `NewsItem`, `SavedNewsItem`, ports (`INewsProvider`, `INewsStore`).
- `infrastructure`: EF store, deterministic in-memory provider, hosted sync worker.

## Data source
- Pull-model sync via `INewsProvider` (mock now). Real RSS/licensed provider can replace it behind the same port.
- Sync interval: `News:SyncIntervalSeconds` (default 300). Dedupes by canonical URL SHA-256 hash.

## Public contract
- `Contracts/INewsQuery.LatestHeadlinesAsync(count)` returns title/source/url/publishedAtUtc.
- Dashboard ticker uses an adapter (`dashboard/infrastructure/NewsQueryTickerProvider`) calling `INewsQuery`; dashboard does not reference news internals.

## Config / secrets (placeholders only)
In `appsettings.json` / user-secrets:
```json
"News": {
  "SyncIntervalSeconds": 300,
  "ShowImages": true,
  "ImageHostAllowlist": [ "images.example.com", "cdn.example.com" ],
  "MaxPageSize": 50
}
```
No provider API keys required for mock. Future provider keys must be supplied via config/user-secrets/env vars only (never committed).

## Security notes
- Provider content treated as untrusted plain text (no HTML rendering).
- Item URLs validated as http/https; frontend opens with `target="_blank" rel="noopener noreferrer"`.
- Images are URL-only (no server-side fetch/SSRF), host-allowlisted, lazy-loaded with fixed aspect ratio; frontend hides broken images.
- No raw provider payloads/tokens/keys logged.

## Extension point
- Newsletter: out of scope. Add a future `NewsletterSubscription` owned table + endpoints behind this module; do not couple to feed tables.
