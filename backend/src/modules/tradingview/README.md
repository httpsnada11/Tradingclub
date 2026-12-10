# TradingView

Owner: TradingView chart workspace and symbol handoff.

Status: scaffold. The manifest is registered as an immersive module in `ScaffoldModuleCatalog`; no chart integration exists yet.

TradingView scripts, widgets and data calls stay in `infrastructure` behind ports. Expose `TradingViewModule` as the only public surface and keep customer-facing DTOs in `api/customer`.
