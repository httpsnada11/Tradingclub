# Trading AI customer API (scaffold)

Customer-facing endpoints for this module belong here and must be mapped under
`/api/trading-ai/...` with `AuthorizationPolicies.CustomerOnly` applied once on
the route group.

Define customer-specific DTOs in this folder; never return domain entities from an
endpoint. Application, domain and infrastructure code stay shared with the admin API.
