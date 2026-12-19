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
- Pull-model sync via `INewsProvider` (`Finnhub` by default, `Mock` selectable). Real RSS/licensed provider can replace it behind the same port.
- Sync interval: `News:SyncIntervalSeconds` (default 300). Dedupes by canonical URL SHA-256 hash.
- Cover enrichment: Cointelegraph's public RSS feed supplies a real story cover when the provider image is missing or a generic publisher logo. Titles are normalized (lowercase, plain quotes/dashes, punctuation stripped, whitespace collapsed) before matching. The parsed feed is cached in memory for 10 minutes; feed failures are logged and never stop the sync.

## Public contract
- `Contracts/INewsQuery.LatestHeadlinesAsync(count)` returns title/source/url/publishedAtUtc.
- Dashboard ticker uses an adapter (`dashboard/infrastructure/NewsQueryTickerProvider`) calling `INewsQuery`; dashboard does not reference news internals.

## Config / secrets (placeholders only)
In `appsettings.json` / user-secrets:
```json
"News": {
  "SyncIntervalSeconds": 300,
  "ShowImages": true,
  "MaxPageSize": 50,
  "Images": {
    "GenericPatterns": [ "static2.finnhub.io/file/publicdatany/hmpimage/" ],
    "AllowedImageHosts": [ "s3-images.ctmedia.io" ]
  },
  "Rss": {
    "Enabled": true,
    "CointelegraphUrl": "https://cointelegraph.com/rss"
  }
}
```
`Rss:Enabled` defaults to true in Development and false elsewhere until the feed is confirmed. Cover URLs must be https on `Images:AllowedImageHosts`. No provider API keys are required for mock. Provider keys must be supplied via config/user-secrets/env vars only (never committed).

## Security notes
- Provider content treated as untrusted plain text (no HTML rendering).
- Item URLs validated as http/https; frontend opens with `target="_blank" rel="noopener noreferrer"`.
- Images are URL-only (no server-side fetch/SSRF), host-allowlisted, lazy-loaded with fixed aspect ratio; frontend hides broken images.
- No raw provider payloads/tokens/keys logged.

## Extension point
- Newsletter: out of scope. Add a future `NewsletterSubscription` owned table + endpoints behind this module; do not couple to feed tables.
