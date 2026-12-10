# Telegram Access

Owner: Paid Telegram invite and access lifecycle.

Status: scaffold. The manifest is registered in `ScaffoldModuleCatalog` with `Entitlement: "telegram-access"`, so `/api/modules` reports it locked for the demo customer.

Telegram API calls stay in `infrastructure` behind ports. Server-side entitlement checks are mandatory before issuing invites or links; never rely on the Apps menu lock alone. Expose `TelegramAccessModule` when behaviour lands.
