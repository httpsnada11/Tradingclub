# Optimus Prime

Owner: Premium automated strategy experience.

Status: scaffold. The manifest is registered in `ScaffoldModuleCatalog`; no strategy execution or subscription checks exist yet.

Expose `OptimusPrimeModule` as the only public surface. Any premium access rule must be enforced server-side, external execution adapters stay in `infrastructure` behind ports, and admin changes go through `api/admin` with `IAuditLog`.
