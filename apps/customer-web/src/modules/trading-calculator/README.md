# Trading Calculator embed

The page embeds TradeQuo's public calculator in an iframe. The app does not
implement sizing, margin, pip-value, swap or currency-conversion logic locally.

## Configuration

The embed origin comes from `APP_CONFIG` in
`apps/customer-web/src/shared/config/app-config.ts`. Defaults:

- `calculator.embedUrl`: `https://calc.tradequo.com`
- `calculator.allowedHosts`: `calc.tradequo.com`
- `featureFlags['Calculator:SupportsDarkTheme']`: `false`

The URL builder clears existing query/hash values and adds exactly two
parameters: `theme` and `locale`. Theme values are whitelisted to `light` and
`dark`; `dark` is only sent when the feature flag is enabled. Locale values are
whitelisted to `en` and default to `en`.

The final URL is revalidated for HTTPS, exact allowlisted hostname and empty
userinfo before it is trusted for the iframe. The external "Open in a new tab"
link uses the same validated URL.

Changing the app theme with dark support enabled reloads the iframe after a
short debounce. This resets any inputs already entered in the calculator.

## Hosting and CSP

The host serving this app must send:

- `Content-Security-Policy: frame-src https://calc.tradequo.com`
- a Permissions-Policy that does not block `clipboard-write` or `fullscreen`
  for `https://calc.tradequo.com`

This repository and its Angular dev server do not currently define a CSP or
Permissions-Policy, so the hosting layer must provide them. If a CSP is added,
allow only `https://calc.tradequo.com` in `frame-src`; do not broaden
`script-src`, `connect-src` or `child-src` for the embed. The provider's own
requests to `home.tradequo.com` and `trading-api.tradequo.com` are governed by
the provider page, not by this app's CSP.

TradeQuo must allow every app origin in its `frame-ancestors` CSP directive or
`X-Frame-Options` configuration. Development uses `http://localhost:4200`;
staging and production must add their real origins before rollout.

There is no `postMessage` listener and the parent app never reads frame
content. If frame messaging is ever added, validate `event.origin` against the
allowlisted origin.

## Known provider limitation

The provider document and assets load, but its app can remain on its own
skeleton while its authentication/symbol requests are pending. The parent app
cannot inspect cross-origin frame content, so it allows 8 seconds for the frame
to load and a further 6 seconds after `load` before replacing the skeleton with
a clear fallback and an "Open in a new tab" button. The iframe remains mounted
behind the fallback but is non-interactive.

Options for a durable solution:

- Ask TradeQuo for an official iframe embed or a documented ready signal.
- Keep the new-tab-only flow, which uses the provider as a first-party page.
- Build the calculators natively in this app.
