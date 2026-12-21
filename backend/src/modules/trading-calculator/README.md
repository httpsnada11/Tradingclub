# Trading Calculator

Owner: embedded TradeQuo calculator experience.

Status: embed-only. The manifest is registered in `ScaffoldModuleCatalog`; the customer web app renders TradeQuo's calculator in an iframe and this backend exposes no calculator endpoints.

A backend is needed only if TradeQuo ever requires signed or tokenised URLs. In that case, issue short-lived scoped URLs server-side, keep signing and validation behind a port in `infrastructure`, and never log tokens or signatures.
