# Social Trading

Embed-only module. The frontend renders My Maa Markets' B2COPY leaderboard
(`https://copy.mymaamarkets.com/external/copy-trading/leaderboard`) in a
sandboxed iframe.

## Backend scope

- No backend endpoints.
- No B2COPY API calls are made by this module today.
- If third-party calls are needed later (for example an SSO token exchange), add
  them in `infrastructure/` behind a port; do not expose internals outside the
  module.

## Frontend configuration

- `AppConfig.socialTrading.embedUrl`:
  `https://copy.mymaamarkets.com/external/copy-trading/leaderboard`
- `AppConfig.socialTrading.allowedHosts`: `["copy.mymaamarkets.com"]`
- Feature flag `SocialTrading:SupportsLightTheme` (default `true`): the B2COPY
  page supports `theme=light|dark`, so the app's current theme is sent and the
  iframe reloads on theme change. Set it to `false` to force `theme=dark`.

The URL builder emits exactly `lang`, `theme` and `layout=embedded` query params
(whitelisted values). The final URL is validated (https, exact allowlisted
hostname, no userinfo).

## Iframe

- `sandbox="allow-scripts allow-same-origin allow-forms allow-popups allow-modals allow-popups-to-escape-sandbox"`
- `referrerpolicy="strict-origin-when-cross-origin"`
- `allowfullscreen`
- No `allow` attribute, no third-party scripts, no `postMessage` listener.
- `allow-modals` and `allow-popups-to-escape-sandbox` are required for profile
  pages/dialogs; remove them if testing confirms they are not needed.

Changing theme updates the iframe `src` after a short debounce and reloads the
widget (resets widget state).

## Hosting / CSP / deployment prerequisites

- CSP `frame-src` must include `https://calc.tradequo.com` and
  `https://copy.mymaamarkets.com`. Do not widen `script-src`.
- My Maa Markets/B2COPY must allow our origins in `frame-ancestors` /
  `X-Frame-Options`: `http://localhost:4200` for development, plus staging and
  production origins.
- The B2COPY embed may require domain allow-listing or SSO parameters per
  environment; provision those with the deployment.

