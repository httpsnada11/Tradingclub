# Calendar customer API

Customer-facing endpoints are mapped under `/api/calendar/...` with
`AuthorizationPolicies.CustomerOnly` applied once on the route group.

| Route | Purpose |
| ----- | ------- |
| `GET /events?from&to&impact&currency&lang` | Events in a range (max 14 days). |
| `GET /days?from&to&tz` | Per-day impact counts in an IANA time zone. |
| `GET /next-high-impact` | Next upcoming high-impact event, or `null`. |
| `GET /status` | `{ lastReceivedUtc, stale }` for the live MetaQuotes feed. |

DTOs live in this folder; domain entities are never returned from an endpoint.
Application, domain and infrastructure code is shared with the machine-only
ingest API in `../ingest`. The `/status` endpoint always returns `stale: false`
in the default `Mock` provider mode.
