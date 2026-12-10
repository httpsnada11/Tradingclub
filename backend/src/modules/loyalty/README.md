# Loyalty

Owner: Referral codes, rewards and payout tracking.

Status: scaffold. The manifest is registered in `ScaffoldModuleCatalog` with the required permission `"loyalty.access"`; no referral or reward ledger exists yet.

Expose `LoyaltyModule` as the only public surface. Customer referral actions go in `api/customer`, reward administration in `api/admin`, and every admin mutation must write to the shared `IAuditLog`.
