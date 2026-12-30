# Journal

Owner: Trading journal and review experience.

Status: implemented backend (customer API, persistence, domain events, and SQL-backed performance aggregates). No schema migrations were modified.

## Implemented Customer Endpoints (`CustomerOnly`)

- **Manual Trades** (`/api/journal/trades`): list, get, create, update, soft-delete.
- **Journal Entries** (`/api/journal/entries`): list, get, create, update, delete (`trade` | `review`). Publishes `JournalEntryCreatedEvent` / `JournalEntryUpdatedEvent` via `IEventBus` after commit.
- **Trade Links** (`/api/journal/entries/{entryId}/trades`): list, link, replace-all (`PUT`), unlink. Trade entries allow 0–1 links; review entries allow 0..N. Uses `SELECT ... FOR UPDATE` on the parent entry row.
- **Notes** (`/api/journal/entries/{entryId}/notes`): paginated list (max 100), get, create, update, delete. Body max 5,000 characters.
- **Tags** (`/api/journal/tags` and `/api/journal/entries/{entryId}/tags`): paginated list (max 100), create, update, delete, assign, list entry tags, remove. `kind` must be `tag` or `setup`; `color` must be null, `#RGB`, or `#RRGGBB`.
- **Attachments** (`/api/journal/entries/{entryId}/attachments`): metadata-only list, download (`X-Content-Type-Options: nosniff`), multipart upload (PNG/JPEG/WebP/PDF, magic-byte check, max 2 MiB, max 10 per entry), delete.
- **Performance** (`/api/journal/performance` and `/api/journal/performance/symbols`): SQL `GROUP BY` aggregates separated by currency (missing currency as `UNSPECIFIED`), filtered by `closed_at_utc`. Supports `30d`, `60d`, `90d`, and `custom` (max 366 days, `toUtc <= now`).
