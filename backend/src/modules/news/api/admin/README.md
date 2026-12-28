# News admin API (stub)

Planned admin endpoints (not implemented yet):
- manage news sources (enable/disable, edit metadata)
- trigger manual sync
- inspect sync health / last run

All admin endpoints must use `AdminOnly` policy and live under `/api/admin/news/*`.
