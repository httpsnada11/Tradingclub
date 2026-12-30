# Strategies & Scanners

Owner: Canonical Instrument Master & Symbol Mapping (XM-056), strategy catalog, and market scanners.

Status: DB schema, EF Core migration, and XM-056 instrument master & symbol mapping backend are active.

Public surface:
- `StrategiesScannersModule` (`Manifest`, `AddStrategiesScannersModule`, `MapStrategiesScannersModule`)
- `IInstrumentCatalog` (`contracts/IInstrumentCatalog.cs`)

Tables owned:
- `instruments`, `instrument_symbol_mappings`
- `strategies`, `strategy_instruments`
- `scanners`, `scanner_runs`, `scanner_hits`, `user_scanner_subscriptions`

Endpoints:
- Customer (`CustomerOnly`): `GET /api/strategies-scanners/instruments`, `GET /api/strategies-scanners/instruments/resolve`
- Admin (`AdminOnly`, audited): `GET/POST/PUT/DELETE /api/admin/instruments`, `GET/POST/DELETE /api/admin/instruments/{id}/mappings`, `POST /api/admin/instruments/test-resolve`
