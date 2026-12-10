# Zoom

Owner: Live club session links and attendance.

Status: scaffold. The manifest is registered in `ScaffoldModuleCatalog`; no Zoom API client exists yet.

All Zoom calls stay in `infrastructure` behind ports. Expose `ZoomModule` as the only public surface and keep meeting credentials out of customer DTOs. Scheduling administration belongs in `api/admin`.
