# Quant

Owner: Quantitative models, backtests and signals.

Status: scaffold. The manifest is registered as an immersive module in `ScaffoldModuleCatalog`; no model execution exists yet.

Keep compute adapters and external data feeds in `infrastructure` behind ports. Expose `QuantModule` when behaviour lands; other modules must not import its application or domain internals.
