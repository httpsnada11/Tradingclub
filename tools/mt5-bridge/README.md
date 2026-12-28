# TradingClub MT5 Bridge (Expert Advisor v1.10)

Single MetaTrader 5 Expert Advisor (`TradingClubBridge.mq5` → `TradingClubBridge.ex5`) that:
1. Syncs account balance/equity/margin, `tradeAllowed` (including `ACCOUNT_TRADE_EXPERT`), open positions, pending orders (`OrdersTotal()`), live Bid/Ask/Spread quotes, throttled real H1 OHLCV bars (`CopyRates`), and incremental closed deals (up to 1,000 per sync) to `POST /api/mt5/sync`.
2. Polls `GET /api/mt5/commands/pending` and executes web orders (`MARKET_BUY`, `MARKET_SELL`, `BUY_LIMIT`, `SELL_LIMIT`, `BUY_STOP`, `SELL_STOP`, `MODIFY_POSITION`, `CLOSE_POSITION` full/partial, `CANCEL_ORDER`) via `CTrade`, then reports results to `POST /api/mt5/commands/{commandId}/result`.

> Economic calendar ingestion remains on the separate existing Service in `tools/mt5-calendar-bridge/`.

## Quick Connect (Step by Step)

1. **Generate a pairing key in TradingClub**
   - Start TradingClub (`npm start` in `Tradingclub/`).
   - Open `http://localhost:4200/connect-mt5`, enter a nickname, and click **Generate API Key**.
   - Copy the one-time **`tc_mt5_...`** key (never stored raw in the database).
   - Click **Download TradingClubBridge.ex5** (or grab `tools/mt5-bridge/TradingClubBridge.ex5` directly).

2. **Copy into MT5 Data Folder**
   - In MT5, open **File → Open Data Folder**.
   - Open **`MQL5\Experts\`** and paste **`TradingClubBridge.ex5`** (replace any older copy).
   - Back in MT5 **Navigator**, right-click **Expert Advisors → Refresh**.

3. **Enable Algo Trading & WebRequest**
   - Turn on **Algo Trading** on the MT5 top toolbar (green icon).
   - Open **Tools → Options → Expert Advisors** (or **Experts** tab in newer builds).
   - Check **Allow WebRequest for listed URL** and add:
     ```text
     http://127.0.0.1:5280
     ```
     *(No trailing slash. Use your public HTTPS API domain in production.)*

4. **Attach to any chart**
   - Drag **TradingClubBridge** onto an open chart (e.g. `EURUSD H1`).
   - **Common** tab: check **Allow Algo Trading**.
   - **Inputs** tab:

| Input | Default | Description |
| --- | --- | --- |
| `InpApiBaseUrl` | `http://127.0.0.1:5280` | Backend base URL (no trailing slash) |
| `InpApiKey` | `""` | Your one-time `tc_mt5_...` key from `/connect-mt5` |
| `InpCommandPollSeconds` | `2` | How often to poll queued web orders |
| `InpSyncSeconds` | `15` | How often to sync account/positions/orders/quotes/deals |
| `InpBarsSyncSeconds` | `60` | How often to sync real H1 OHLCV bars |
| `InpSyncMarketBars` | `true` | Send real H1 bars for AI regime analysis |
| `InpWatchlistSymbols` | `XAUUSD,EURUSD,GBPUSD,USDJPY,BTCUSD` | Symbols for live quotes & H1 bars (open/pending symbols auto-included) |
| `InpHistoryLookbackDays` | `30` | Initial closed-deal backfill window |
| `InpDeviationPoints` | `30` | Max slippage (points) for market orders |
| `InpMagicNumber` | `20261224` | Magic number assigned to web trades |
| `InpTimeoutMs` | `8000` | HTTP request timeout (ms) |

   - Click **OK**. Within ~5–15 seconds, the TradingClub header switcher displays a **green dot (`Running`)**, login, server, balance, and equity.

## Compile `.mq5` → `.ex5` in MetaEditor (if editing source)

1. Open `TradingClubBridge.mq5` in MetaEditor and press **F7** (Compile) — produces `TradingClubBridge.ex5` with `0 errors, 0 warnings`.
2. Keep the compiled `TradingClubBridge.ex5` in `tools/mt5-bridge/` so `GET /api/accounts/mt5/bridge/download` serves the latest build.

## Troubleshooting

- **Error `5203` or `4014` in Experts tab:** Whitelist `InpApiBaseUrl` under **Tools → Options → Expert Advisors → Allow WebRequest for listed URL** (exact host/port, no trailing slash).
- **HTTP `401` / `403`:** Key is wrong or revoked — rotate/regenerate on `/connect-mt5` or `/broker → Accounts` and paste the new key into `InpApiKey`.
- **Algo Trading disabled:** Turn on toolbar **Algo Trading**, enable **Allow Algo Trading** in EA Common settings, and verify your broker permits Expert Advisors on that account.
- **No quotes / bars for a symbol:** Make sure the exact broker symbol name (e.g. `XAUUSDm` if your broker adds suffixes) is in `InpWatchlistSymbols` and available in Market Watch.
