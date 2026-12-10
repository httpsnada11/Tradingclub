# Trading Calculator

Owner: Position sizing, risk and pip-value calculators.

Status: scaffold. The manifest is registered in `ScaffoldModuleCatalog`; no calculator logic exists yet.

Prefer pure domain calculators with unit tests and no external dependencies. Expose `TradingCalculatorModule` when behaviour lands; if live pricing is needed, keep the data provider behind a port in `infrastructure`.
