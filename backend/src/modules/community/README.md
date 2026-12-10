# Community

Owner: Trader community channels, ideas and market discussion.

Status: scaffold. The manifest is registered in `ScaffoldModuleCatalog`; no channels, posts or moderation exist yet.

Expose `CommunityModule` as the only public surface. Keep customer participation endpoints in `api/customer`, moderation in `api/admin`, and audit all admin data changes through the shared `IAuditLog`.
