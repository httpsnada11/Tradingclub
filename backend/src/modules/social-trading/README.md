# Social Trading

Embeds My Maa Markets' B2COPY copy-trading UI in a sandboxed iframe. When B2COPY
SSO is configured the iframe opens a short-lived, backend-issued token URL;
otherwise it falls back to the public leaderboard
(`https://copy.mymaamarkets.com/external/copy-trading/leaderboard`).

## Backend

### Endpoint

`GET /api/social-trading/auth-url` (customer audience only)

- Optional query param `accountId` (internal `mt5_accounts.id`); `account_id` and
  `login` query params are ignored.
- Selects the signed-in user's own MT5 account (`mt5_accounts`, never
  `connected_accounts`) and asks B2COPY's standalone auth API for a fresh URL. The
  MT login never comes from the browser; `userId` comes from `ICurrentUser`.
- Responses: `200 { "url": "..." }` or `{ "error_code": ... }` with
  `404 NO_LINKED_MT_ACCOUNT`, `404 ACCOUNT_NOT_FOUND`, `429 RATE_LIMITED`,
  `502 B2COPY_UPSTREAM_ERROR`, `503 SSO_NOT_CONFIGURED` or `504 B2COPY_TIMEOUT`.
  Every response is `Cache-Control: no-store, private`. `401` only means the JWT is
  missing or invalid; business failures never use `401`.
- Rate limited per client IP (fixed window).
- Never logs the B2COPY URL, token, request/response JSON or the secret key: only the
  outcome category, upstream status code and elapsed milliseconds.

### Module structure

- `application/`: `IB2CopyAuthClient`, `IMt5OwnershipVerifier`,
  `SocialTradingAuthService`, request/result DTOs.
- `infrastructure/`: `StandaloneB2CopyAuthClient`, `DefaultMt5OwnershipVerifier`.
- `api/`: customer endpoint and rate limiter.

### Configuration

All settings live under `SocialTrading:B2Copy` (option names only):

- `SocialTrading:B2Copy:Enabled`
- `SocialTrading:B2Copy:BaseUrl`
- `SocialTrading:B2Copy:SecretKey`
- `SocialTrading:B2Copy:InvestmentPlatformId`
- `SocialTrading:B2Copy:AllowedHost`
- `SocialTrading:B2Copy:AllowedBrokerServers`
- `SocialTrading:B2Copy:OwnershipCheck`
- `SocialTrading:B2Copy:TimeoutSeconds`
- `SocialTrading:B2Copy:RateLimitPerMinute`

`SocialTrading:B2Copy:SecretKey` must come from environment variables or user
secrets (for example `SocialTrading__B2Copy__SecretKey`). Never commit it to
`appsettings*.json`, logs, errors, frontend code or git.

When any of them is missing the endpoint answers `503 SSO_NOT_CONFIGURED` and the
frontend keeps showing the public leaderboard. The app starts with no settings in
every environment.

### Ownership check limitation

The default `IMt5OwnershipVerifier` is a placeholder:

- Development and Testing allow the request.
- Staging and Production fail closed (`404 NO_LINKED_MT_ACCOUNT`, no B2COPY call)
  until a real verifier is registered.
- `SocialTrading:B2Copy:OwnershipCheck` set to `Disabled` allows the request in
  every environment and logs a warning.

> **`OwnershipCheck=Disabled` must never be used in production.** It switches off
> MT5 account ownership verification, so a crafted account selection could reach
> B2COPY without the user proving they own that MT account. Production must run
> with a real ownership verifier (or fail closed), never with `Disabled`.

### Enabling on staging

1. Set the `SocialTrading:B2Copy:*` option names above in the staging environment;
   the secret only via environment variables or user secrets.
2. Leave `OwnershipCheck` at its default unless a real `IMt5OwnershipVerifier` for
   staging is deployed. Do not set it to `Disabled`.
3. Confirm B2Broker has allow-listed the staging origins and issued the platform id
   and secret key.
4. Run the checklist below.

### Open B2Broker questions

- Token lifetime and whether a token URL is single use.
- Whether the token URL lands on an embedded-friendly page (`layout=embedded`) and
  how the user stays inside the iframe flow after redirects.
- Whether B2COPY sets session cookies inside a third-party iframe (they need
  `SameSite=None; Secure`).
- `frame-ancestors` / `X-Frame-Options` on both the token host and its redirect
  target.

### Staging test checklist

- `curl.exe -sI https://<b2copy-token-host>/` and check the
  `Content-Security-Policy: frame-ancestors` header includes the staging origin.
- `curl.exe -sI https://<b2copy-redirect-target>/` and check the same header there.
- `curl.exe -sI <staging-backend>/api/social-trading/auth-url` returns `401` without
  a JWT.
- With a customer JWT: `200`, `Cache-Control: no-store, private`, and the returned
  `url` host equals the configured `SocialTrading:B2Copy:AllowedHost`.
- Check the backend logs contain no token, URL or secret key.

## Frontend (customer web)

- `AppConfig.socialTrading.embedUrl`, `allowedHosts` and `ssoAllowedHosts`
  (`app-config.ts`).

Flow:

- `SocialTradingAuthFacade` calls `GET /api/social-trading/auth-url` through the
  shared `ApiClient` (8 s client timeout) and never B2COPY directly. It returns typed
  results (`success`, `no-linked-account`, `unavailable`); `error_code` never reaches
  the template.
- `SocialTradingEmbedService.buildSso(url)` validates https, no userinfo and an
  exact host in `ssoAllowedHosts`, and returns the URL verbatim: no
  lang/theme/layout params are added and the query string is preserved. `build()`
  (public leaderboard with `lang`, `theme`, `layout=embedded`) is unchanged.
- The page keeps the iframe unset while the first auth request is in flight (so the
  15 s iframe timer cannot start), embeds the SSO URL when valid and the public
  leaderboard otherwise, and fetches a fresh URL on load, theme change (200 ms
  debounce, `SocialTrading:SupportsLightTheme`) and Retry.
- `EmbedFrameComponent` supports `deferRetry` / `retryRequested`: Social Trading lets
  the page fetch a fresh token before recreating the iframe; the trading calculator
  keeps the default immediate retry.
- A notice linking to `/connect-mt5` is shown when the backend reports
  `NO_LINKED_MT_ACCOUNT`, or when SSO is inactive and the MT5 state (after loading)
  has no account with `accountLogin > 0`. It is hidden when SSO is active.
- The issued URL is never written to storage, the router or the console.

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
