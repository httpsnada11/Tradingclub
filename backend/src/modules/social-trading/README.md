# Social Trading

Owner: TradeQuo copy-trading leaderboard and strategy discovery.

Status: scaffold. The manifest is registered in `ScaffoldModuleCatalog`; no TradeQuo integration exists yet.

TradeQuo API calls stay in `infrastructure` behind ports. Expose `SocialTradingModule` as the only public surface and never import another module's internals.
