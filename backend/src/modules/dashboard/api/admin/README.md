# Dashboard admin API (scaffold)

Admin-only dashboard endpoints belong here and must be mapped under
`/api/admin/dashboard/...`.

Rules:

- Apply `AuthorizationPolicies.AdminOnly` once on the route group:
  `app.MapGroup("/api/admin/dashboard").RequireAuthorization(AuthorizationPolicies.AdminOnly)`.
- Define admin-specific DTOs in this folder. Never return domain entities from an endpoint.
- Inject `IAuditLog` (from `MyBackend.Shared.Audit`) and record an entry for every
  data-changing operation.
- Keep `application/`, `domain/` and `infrastructure/` shared with the customer API.
