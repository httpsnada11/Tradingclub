# Trading AI Assistance

Owner: AI trading co-pilot experience.

Status: scaffold. The manifest is registered as an immersive module in `ScaffoldModuleCatalog`; no model calls exist yet.

Keep all AI provider calls in `infrastructure` behind ports. Expose `TradingAiModule` as the only public surface, and never let another module import this module's application or domain internals.
