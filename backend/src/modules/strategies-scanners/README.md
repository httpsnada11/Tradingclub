# Strategies & Scanners

Owner: Strategy catalog and market scanners.

Status: scaffold. The manifest is registered in `ScaffoldModuleCatalog`; no scanner engine or strategy catalog exists yet.

Expose `StrategiesScannersModule` when behaviour lands. Keep scan rules in `domain`/`application`, customer endpoints in `api/customer`, authoring in `api/admin`, and external market-data feeds behind ports in `infrastructure`.
