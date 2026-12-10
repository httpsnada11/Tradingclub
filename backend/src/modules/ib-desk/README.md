# IB Desk

Owner: Introducing-broker clients, commissions and payouts.

Status: scaffold. The manifest is registered in `ScaffoldModuleCatalog` with the required permission `"ib-desk.access"`, so access is checked server-side as well as shown in the Apps menu.

Expose `IbDeskModule` when behaviour lands. Keep IB data private to this module, put customer endpoints in `api/customer`, back-office operations in `api/admin`, and audit admin changes with `IAuditLog`.
