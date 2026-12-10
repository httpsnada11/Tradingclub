# Trading AI admin API (scaffold)

Admin-only endpoints for this module belong here and must be mapped under
`/api/admin/trading-ai/...` with `AuthorizationPolicies.AdminOnly` applied once on
the route group.

Define admin-specific DTOs in this folder; never return domain entities from an
endpoint. Inject `IAuditLog` and record an entry for every data-changing operation.
Application, domain and infrastructure code stay shared with the customer API.
