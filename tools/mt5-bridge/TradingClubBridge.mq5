//+------------------------------------------------------------------+
//|                                            TradingClubBridge.mq5 |
//|     Multi-Account MT5 Sync & Web Trading Expert Advisor (v1.10)  |
//|     Calendar ingestion stays in TradingClubCalendarBridge.mq5    |
//+------------------------------------------------------------------+
#property copyright "TradingClub / X-Markets"
#property version   "1.10"
#property description "Syncs MT5 account, positions, pending orders, quotes, H1 bars, and deals; executes web trade commands."

#include <Trade\Trade.mqh>

input string InpApiBaseUrl          = "http://127.0.0.1:5280"; // No trailing slash
input string InpApiKey              = "";                      // Per-account tc_mt5_... key
input int    InpCommandPollSeconds  = 2;                       // Poll interval for web commands
input int    InpSyncSeconds         = 15;                      // Periodic account/position/deal sync
input int    InpBarsSyncSeconds     = 60;                      // Interval for H1 OHLCV bar sync
input bool   InpSyncMarketBars      = true;                    // Sync real H1 bars for AI regime engine
input string InpWatchlistSymbols    = "XAUUSD,EURUSD,GBPUSD,USDJPY,BTCUSD"; // Quotes & bars watchlist
input int    InpHistoryLookbackDays = 30;                      // Initial deal history backfill window
input int    InpDeviationPoints     = 30;                      // Max slippage in points for market orders
input ulong  InpMagicNumber         = 20261224;                // Magic number for web-initiated trades
input int    InpTimeoutMs           = 8000;                    // HTTP WebRequest timeout (ms)

CTrade   g_trade;
string   g_baseUrl            = "";
bool     g_pendingSync        = true;
datetime g_lastSyncAt         = 0;
datetime g_lastPollAt         = 0;
datetime g_lastBarSyncAt      = 0;
datetime g_lastDealSyncServer = 0;
datetime g_backoffUntil       = 0;
int      g_failureCount       = 0;
bool     g_inTimer            = false;

//+------------------------------------------------------------------+
//| Expert initialization                                            |
//+------------------------------------------------------------------+
int OnInit()
{
   g_baseUrl = TrimTrailingSlash(InpApiBaseUrl);
   if(StringLen(g_baseUrl) == 0)
   {
      Print("TradingClubBridge: InpApiBaseUrl is empty.");
      return INIT_PARAMETERS_INCORRECT;
   }
   if(StringLen(InpApiKey) == 0)
   {
      Print("TradingClubBridge: InpApiKey is empty. Generate a key in /connect-mt5 first.");
      return INIT_PARAMETERS_INCORRECT;
   }

   g_trade.SetExpertMagicNumber(InpMagicNumber);
   g_trade.SetDeviationInPoints(InpDeviationPoints);
   g_trade.LogLevel(LOG_LEVEL_ERRORS);

   g_pendingSync   = true;
   g_lastSyncAt    = 0;
   g_lastPollAt    = 0;
   g_lastBarSyncAt = 0;
   g_backoffUntil  = 0;
   g_failureCount  = 0;

   if(!EventSetTimer(1))
   {
      Print("TradingClubBridge: EventSetTimer(1) failed. Error ", GetLastError());
      return INIT_FAILED;
   }

   Print("TradingClubBridge: Initialized for ", g_baseUrl, " (poll=", InpCommandPollSeconds, "s, sync=", InpSyncSeconds, "s).");
   return INIT_SUCCEEDED;
}

//+------------------------------------------------------------------+
//| Expert deinitialization                                          |
//+------------------------------------------------------------------+
void OnDeinit(const int reason)
{
   EventKillTimer();
   Print("TradingClubBridge: Stopped (reason=", reason, ").");
}

//+------------------------------------------------------------------+
//| Debounced trade transaction hook (never calls WebRequest here)   |
//+------------------------------------------------------------------+
void OnTradeTransaction(const MqlTradeTransaction &trans,
                        const MqlTradeRequest &request,
                        const MqlTradeResult &result)
{
   if(trans.type == TRADE_TRANSACTION_DEAL_ADD
      || trans.type == TRADE_TRANSACTION_ORDER_ADD
      || trans.type == TRADE_TRANSACTION_ORDER_DELETE
      || trans.type == TRADE_TRANSACTION_POSITION)
   {
      g_pendingSync = true;
   }
}

//+------------------------------------------------------------------+
//| Main non-blocking 1-second timer loop                            |
//+------------------------------------------------------------------+
void OnTimer()
{
   if(g_inTimer)
      return;

   g_inTimer = true;
   datetime now = TimeLocal();

   if(now >= g_backoffUntil)
   {
      int syncInterval = (int)MathMax(5, InpSyncSeconds);
      int pollInterval = (int)MathMax(1, InpCommandPollSeconds);

      bool shouldSync = (g_lastSyncAt == 0)
         || (g_pendingSync && (now - g_lastSyncAt) >= 2)
         || ((now - g_lastSyncAt) >= syncInterval);

      if(shouldSync)
      {
         g_pendingSync = false;
         if(SyncAccountState())
         {
            g_lastSyncAt = TimeLocal();
            ResetBackoff();
         }
         else
         {
            g_lastSyncAt = TimeLocal();
            g_pendingSync = true;
         }
      }

      if(TimeLocal() >= g_backoffUntil && (g_lastPollAt == 0 || (TimeLocal() - g_lastPollAt) >= pollInterval))
      {
         g_lastPollAt = TimeLocal();
         PollAndExecuteCommands();
      }
   }

   g_inTimer = false;
}

//+------------------------------------------------------------------+
//| Sync account metadata, open positions, and incremental deals     |
//+------------------------------------------------------------------+
bool SyncAccountState()
{
   long   login         = AccountInfoInteger(ACCOUNT_LOGIN);
   string brokerServer  = AccountInfoString(ACCOUNT_SERVER);
   string currency      = AccountInfoString(ACCOUNT_CURRENCY);
   long   tradeMode     = AccountInfoInteger(ACCOUNT_TRADE_MODE);
   string accountType   = (tradeMode == ACCOUNT_TRADE_MODE_REAL) ? "Real" : "Demo";
   int    leverage      = (int)AccountInfoInteger(ACCOUNT_LEVERAGE);
   double balance       = AccountInfoDouble(ACCOUNT_BALANCE);
   double equity        = AccountInfoDouble(ACCOUNT_EQUITY);
   double margin        = AccountInfoDouble(ACCOUNT_MARGIN);
   double freeMargin    = AccountInfoDouble(ACCOUNT_MARGIN_FREE);
   double floatingProf  = AccountInfoDouble(ACCOUNT_PROFIT);
   bool   termConnected = (TerminalInfoInteger(TERMINAL_CONNECTED) != 0);
   bool   tradeAllowed  = (TerminalInfoInteger(TERMINAL_TRADE_ALLOWED) != 0)
                       && (MQLInfoInteger(MQL_TRADE_ALLOWED) != 0)
                       && (AccountInfoInteger(ACCOUNT_TRADE_EXPERT) != 0);

   int gmtOffset = ServerGmtOffsetSeconds();

   string json = "{";
   json += "\"login\":" + IntegerToString(login);
   json += ",\"brokerServer\":\"" + JsonEscape(brokerServer) + "\"";
   json += ",\"accountType\":\"" + accountType + "\"";
   json += ",\"currency\":\"" + JsonEscape(currency) + "\"";
   json += ",\"leverage\":" + IntegerToString(leverage);
   json += ",\"balance\":" + DoubleToString(balance, 2);
   json += ",\"equity\":" + DoubleToString(equity, 2);
   json += ",\"margin\":" + DoubleToString(margin, 2);
   json += ",\"freeMargin\":" + DoubleToString(freeMargin, 2);
   json += ",\"floatingProfit\":" + DoubleToString(floatingProf, 2);
   json += ",\"terminalConnected\":" + (termConnected ? "true" : "false");
   json += ",\"tradeAllowed\":" + (tradeAllowed ? "true" : "false");
   json += ",\"openPositions\":" + BuildOpenPositionsJson(gmtOffset);
   json += ",\"pendingOrders\":" + BuildPendingOrdersJson(gmtOffset);
   json += ",\"quotes\":" + BuildQuotesJson();

   bool includeBars = InpSyncMarketBars
      && (g_lastBarSyncAt == 0 || (TimeLocal() - g_lastBarSyncAt) >= MathMax(30, InpBarsSyncSeconds));
   if(includeBars)
      json += ",\"bars\":" + BuildBarsJson(gmtOffset);

   datetime maxSeenServer = g_lastDealSyncServer;
   json += ",\"deals\":" + BuildDealsJson(gmtOffset, maxSeenServer);
   json += "}";

   string responseBody = "";
   int status = HttpRequest("POST", g_baseUrl + "/api/mt5/sync", json, responseBody);
   if(status >= 200 && status < 300)
   {
      if(maxSeenServer > g_lastDealSyncServer)
         g_lastDealSyncServer = maxSeenServer;
      if(includeBars)
         g_lastBarSyncAt = TimeLocal();
      return true;
   }

   HandleHttpFailure("sync", status);
   return false;
}

//+------------------------------------------------------------------+
//| Build open positions JSON array                                  |
//+------------------------------------------------------------------+
string BuildOpenPositionsJson(int gmtOffset)
{
   string arr = "[";
   int total = PositionsTotal();
   bool first = true;

   for(int i = 0; i < total; i++)
   {
      ulong ticket = PositionGetTicket(i);
      if(ticket == 0 || !PositionSelectByTicket(ticket))
         continue;

      string symbol    = PositionGetString(POSITION_SYMBOL);
      long   ptype     = PositionGetInteger(POSITION_TYPE);
      string typeStr   = (ptype == POSITION_TYPE_BUY) ? "BUY" : "SELL";
      double vol       = PositionGetDouble(POSITION_VOLUME);
      double priceOpen = PositionGetDouble(POSITION_PRICE_OPEN);
      double sl        = PositionGetDouble(POSITION_SL);
      double tp        = PositionGetDouble(POSITION_TP);
      double priceCur  = PositionGetDouble(POSITION_PRICE_CURRENT);
      double swap      = PositionGetDouble(POSITION_SWAP);
      double profit    = PositionGetDouble(POSITION_PROFIT);
      string comment   = PositionGetString(POSITION_COMMENT);
      datetime openSrv = (datetime)PositionGetInteger(POSITION_TIME);
      int digits       = (int)SymbolInfoInteger(symbol, SYMBOL_DIGITS);
      if(digits <= 0) digits = 5;

      if(!first) arr += ",";
      first = false;

      arr += "{";
      arr += "\"ticket\":" + IntegerToString((long)ticket);
      arr += ",\"symbol\":\"" + JsonEscape(symbol) + "\"";
      arr += ",\"type\":\"" + typeStr + "\"";
      arr += ",\"volume\":" + DoubleToString(vol, 4);
      arr += ",\"priceOpen\":" + DoubleToString(priceOpen, digits);
      arr += ",\"sl\":" + (sl > 0.0 ? DoubleToString(sl, digits) : "null");
      arr += ",\"tp\":" + (tp > 0.0 ? DoubleToString(tp, digits) : "null");
      arr += ",\"priceCurrent\":" + DoubleToString(priceCur, digits);
      arr += ",\"swap\":" + DoubleToString(swap, 2);
      arr += ",\"profit\":" + DoubleToString(profit, 2);
      arr += ",\"comment\":\"" + JsonEscape(comment) + "\"";
      arr += ",\"openTimeUtc\":\"" + FormatIsoUtc(openSrv - gmtOffset) + "\"";
      arr += "}";
   }

   arr += "]";
   return arr;
}

//+------------------------------------------------------------------+
//| Build pending orders JSON array (OrdersTotal)                    |
//+------------------------------------------------------------------+
string BuildPendingOrdersJson(int gmtOffset)
{
   string arr = "[";
   int total = OrdersTotal();
   bool first = true;

   for(int i = 0; i < total; i++)
   {
      ulong ticket = OrderGetTicket(i);
      if(ticket == 0 || !OrderSelect(ticket))
         continue;

      long otype = OrderGetInteger(ORDER_TYPE);
      string typeStr = "PENDING";
      if(otype == ORDER_TYPE_BUY_LIMIT) typeStr = "BUY_LIMIT";
      else if(otype == ORDER_TYPE_SELL_LIMIT) typeStr = "SELL_LIMIT";
      else if(otype == ORDER_TYPE_BUY_STOP) typeStr = "BUY_STOP";
      else if(otype == ORDER_TYPE_SELL_STOP) typeStr = "SELL_STOP";
      else if(otype == ORDER_TYPE_BUY_STOP_LIMIT) typeStr = "BUY_STOP_LIMIT";
      else if(otype == ORDER_TYPE_SELL_STOP_LIMIT) typeStr = "SELL_STOP_LIMIT";
      else continue;

      string symbol    = OrderGetString(ORDER_SYMBOL);
      double vol       = OrderGetDouble(ORDER_VOLUME_CURRENT);
      double priceOpen = OrderGetDouble(ORDER_PRICE_OPEN);
      double sl        = OrderGetDouble(ORDER_SL);
      double tp        = OrderGetDouble(ORDER_TP);
      double priceCur  = OrderGetDouble(ORDER_PRICE_CURRENT);
      string comment   = OrderGetString(ORDER_COMMENT);
      datetime setupSrv = (datetime)OrderGetInteger(ORDER_TIME_SETUP);
      int digits       = (int)SymbolInfoInteger(symbol, SYMBOL_DIGITS);
      if(digits <= 0) digits = 5;

      if(!first) arr += ",";
      first = false;

      arr += "{";
      arr += "\"ticket\":" + IntegerToString((long)ticket);
      arr += ",\"symbol\":\"" + JsonEscape(symbol) + "\"";
      arr += ",\"type\":\"" + typeStr + "\"";
      arr += ",\"volume\":" + DoubleToString(vol, 4);
      arr += ",\"priceOpen\":" + DoubleToString(priceOpen, digits);
      arr += ",\"sl\":" + (sl > 0.0 ? DoubleToString(sl, digits) : "null");
      arr += ",\"tp\":" + (tp > 0.0 ? DoubleToString(tp, digits) : "null");
      arr += ",\"priceCurrent\":" + DoubleToString(priceCur, digits);
      arr += ",\"comment\":\"" + JsonEscape(comment) + "\"";
      arr += ",\"placedAtUtc\":\"" + FormatIsoUtc(setupSrv - gmtOffset) + "\"";
      arr += "}";
   }

   arr += "]";
   return arr;
}

//+------------------------------------------------------------------+
//| Helper to collect unique watchlist + open + pending symbols      |
//+------------------------------------------------------------------+
int CollectTrackedSymbols(string &outSymbols[])
{
   ArrayResize(outSymbols, 0);
   string raw[];
   int count = StringSplit(InpWatchlistSymbols, ',', raw);
   for(int i = 0; i < count; i++)
      AddUniqueSymbol(outSymbols, raw[i]);

   int posTotal = PositionsTotal();
   for(int i = 0; i < posTotal; i++)
   {
      ulong t = PositionGetTicket(i);
      if(t > 0 && PositionSelectByTicket(t))
         AddUniqueSymbol(outSymbols, PositionGetString(POSITION_SYMBOL));
   }

   int ordTotal = OrdersTotal();
   for(int i = 0; i < ordTotal; i++)
   {
      ulong t = OrderGetTicket(i);
      if(t > 0 && OrderSelect(t))
         AddUniqueSymbol(outSymbols, OrderGetString(ORDER_SYMBOL));
   }

   return ArraySize(outSymbols);
}

void AddUniqueSymbol(string &arr[], string rawSym)
{
   string s = rawSym;
   StringTrimLeft(s);
   StringTrimRight(s);
   if(StringLen(s) == 0)
      return;

   int n = ArraySize(arr);
   if(n >= 16)
      return;

   for(int i = 0; i < n; i++)
   {
      if(arr[i] == s)
         return;
   }

   ArrayResize(arr, n + 1);
   arr[n] = s;
}

//+------------------------------------------------------------------+
//| Build live Bid/Ask/Spread JSON array for tracked symbols         |
//+------------------------------------------------------------------+
string BuildQuotesJson()
{
   string symbols[];
   int n = CollectTrackedSymbols(symbols);
   string arr = "[";
   bool first = true;

   for(int i = 0; i < n; i++)
   {
      string sym = symbols[i];
      if(!SymbolSelect(sym, true))
         continue;

      MqlTick tick;
      if(!SymbolInfoTick(sym, tick) || tick.bid <= 0.0 || tick.ask <= 0.0)
         continue;

      int digits = (int)SymbolInfoInteger(sym, SYMBOL_DIGITS);
      if(digits <= 0) digits = 5;
      long spread = SymbolInfoInteger(sym, SYMBOL_SPREAD);

      if(!first) arr += ",";
      first = false;

      arr += "{";
      arr += "\"symbol\":\"" + JsonEscape(sym) + "\"";
      arr += ",\"bid\":" + DoubleToString(tick.bid, digits);
      arr += ",\"ask\":" + DoubleToString(tick.ask, digits);
      arr += ",\"spreadPoints\":" + IntegerToString(spread);
      arr += ",\"digits\":" + IntegerToString(digits);
      arr += "}";
   }

   arr += "]";
   return arr;
}

//+------------------------------------------------------------------+
//| Build real H1 OHLCV bars JSON array via CopyRates (max 100/sym)  |
//+------------------------------------------------------------------+
string BuildBarsJson(int gmtOffset)
{
   string raw[];
   int count = StringSplit(InpWatchlistSymbols, ',', raw);
   string arr = "[";
   bool first = true;
   int symbolsSent = 0;

   for(int i = 0; i < count && symbolsSent < 5; i++)
   {
      string sym = raw[i];
      StringTrimLeft(sym);
      StringTrimRight(sym);
      if(StringLen(sym) == 0 || !SymbolSelect(sym, true))
         continue;

      MqlRates rates[];
      int copied = CopyRates(sym, PERIOD_H1, 0, 100, rates);
      if(copied <= 0)
         continue;

      int digits = (int)SymbolInfoInteger(sym, SYMBOL_DIGITS);
      if(digits <= 0) digits = 5;

      for(int j = 0; j < copied; j++)
      {
         if(!first) arr += ",";
         first = false;

         arr += "{";
         arr += "\"symbol\":\"" + JsonEscape(sym) + "\"";
         arr += ",\"timeframe\":\"H1\"";
         arr += ",\"barTimeUtc\":\"" + FormatIsoUtc(rates[j].time - gmtOffset) + "\"";
         arr += ",\"open\":" + DoubleToString(rates[j].open, digits);
         arr += ",\"high\":" + DoubleToString(rates[j].high, digits);
         arr += ",\"low\":" + DoubleToString(rates[j].low, digits);
         arr += ",\"close\":" + DoubleToString(rates[j].close, digits);
         arr += ",\"volume\":" + IntegerToString(rates[j].tick_volume);
         arr += "}";
      }
      symbolsSent++;
   }

   arr += "]";
   return arr;
}

//+------------------------------------------------------------------+
//| Build incremental closed deals JSON array                        |
//+------------------------------------------------------------------+
string BuildDealsJson(int gmtOffset, datetime &maxSeenServer)
{
   datetime serverNow = TimeTradeServer();
   datetime fromTime;
   if(g_lastDealSyncServer > 0)
      fromTime = g_lastDealSyncServer - 300; // 5-min overlap for late broker drift
   else
      fromTime = serverNow - (datetime)(MathMax(1, InpHistoryLookbackDays) * 86400);

   if(!HistorySelect(fromTime, serverNow + 60))
      return "[]";

   int total = HistoryDealsTotal();
   int cap = (int)MathMin(total, 1000); // Guard payload size while capturing full lookback
   int startIdx = (total > cap) ? (total - cap) : 0;

   string arr = "[";
   bool first = true;

   for(int i = startIdx; i < total; i++)
   {
      ulong dealTicket = HistoryDealGetTicket(i);
      if(dealTicket == 0)
         continue;

      long dealType = HistoryDealGetInteger(dealTicket, DEAL_TYPE);
      if(dealType != DEAL_TYPE_BUY && dealType != DEAL_TYPE_SELL)
         continue;

      long   entry     = HistoryDealGetInteger(dealTicket, DEAL_ENTRY);
      long   orderTkt  = HistoryDealGetInteger(dealTicket, DEAL_ORDER);
      long   posId     = HistoryDealGetInteger(dealTicket, DEAL_POSITION_ID);
      string symbol    = HistoryDealGetString(dealTicket, DEAL_SYMBOL);
      double vol       = HistoryDealGetDouble(dealTicket, DEAL_VOLUME);
      double price     = HistoryDealGetDouble(dealTicket, DEAL_PRICE);
      double comm      = HistoryDealGetDouble(dealTicket, DEAL_COMMISSION);
      double swap      = HistoryDealGetDouble(dealTicket, DEAL_SWAP);
      double profit    = HistoryDealGetDouble(dealTicket, DEAL_PROFIT);
      double fee       = HistoryDealGetDouble(dealTicket, DEAL_FEE);
      double sl        = HistoryDealGetDouble(dealTicket, DEAL_SL);
      double tp        = HistoryDealGetDouble(dealTicket, DEAL_TP);
      string comment   = HistoryDealGetString(dealTicket, DEAL_COMMENT);
      datetime dealSrv = (datetime)HistoryDealGetInteger(dealTicket, DEAL_TIME);

      if(dealSrv > maxSeenServer)
         maxSeenServer = dealSrv;

      string typeStr  = (dealType == DEAL_TYPE_BUY) ? "BUY" : "SELL";
      string entryStr = "IN";
      if(entry == DEAL_ENTRY_OUT) entryStr = "OUT";
      else if(entry == DEAL_ENTRY_INOUT) entryStr = "INOUT";
      else if(entry == DEAL_ENTRY_OUT_BY) entryStr = "OUT_BY";

      int digits = (int)SymbolInfoInteger(symbol, SYMBOL_DIGITS);
      if(digits <= 0) digits = 5;

      if(!first) arr += ",";
      first = false;

      arr += "{";
      arr += "\"ticket\":" + IntegerToString((long)dealTicket);
      arr += ",\"order\":" + IntegerToString(orderTkt);
      arr += ",\"positionId\":" + IntegerToString(posId);
      arr += ",\"symbol\":\"" + JsonEscape(symbol) + "\"";
      arr += ",\"type\":\"" + typeStr + "\"";
      arr += ",\"entry\":\"" + entryStr + "\"";
      arr += ",\"volume\":" + DoubleToString(vol, 4);
      arr += ",\"price\":" + DoubleToString(price, digits);
      arr += ",\"commission\":" + DoubleToString(comm, 2);
      arr += ",\"swap\":" + DoubleToString(swap, 2);
      arr += ",\"profit\":" + DoubleToString(profit, 2);
      arr += ",\"fee\":" + DoubleToString(fee, 2);
      arr += ",\"sl\":" + (sl > 0.0 ? DoubleToString(sl, digits) : "null");
      arr += ",\"tp\":" + (tp > 0.0 ? DoubleToString(tp, digits) : "null");
      arr += ",\"comment\":\"" + JsonEscape(comment) + "\"";
      arr += ",\"timeUtc\":\"" + FormatIsoUtc(dealSrv - gmtOffset) + "\"";
      arr += "}";
   }

   arr += "]";
   return arr;
}

//+------------------------------------------------------------------+
//| Poll pending web trade commands and execute via CTrade           |
//+------------------------------------------------------------------+
void PollAndExecuteCommands()
{
   string body = "";
   int status = HttpRequest("GET", g_baseUrl + "/api/mt5/commands/pending", "", body);
   if(status < 200 || status >= 300)
   {
      HandleHttpFailure("commands/pending", status);
      return;
   }

   ResetBackoff();
   int arrStart = StringFind(body, "\"commands\":[");
   if(arrStart < 0)
      return;

   int pos = StringFind(body, "{", arrStart + 12);
   while(pos >= 0)
   {
      int objEnd = FindMatchingBrace(body, pos);
      if(objEnd < 0)
         break;

      string obj = StringSubstr(body, pos, objEnd - pos + 1);
      ExecuteSingleCommand(obj);
      pos = StringFind(body, "{", objEnd + 1);
   }
}

//+------------------------------------------------------------------+
//| Execute one TradeCommand object and POST result immediately      |
//+------------------------------------------------------------------+
void ExecuteSingleCommand(string obj)
{
   string commandId = JsonGetString(obj, "commandId");
   string action    = JsonGetString(obj, "action");
   string symbol    = JsonGetString(obj, "symbol");
   double volume    = JsonGetDouble(obj, "volume");
   double price     = JsonGetDouble(obj, "price");
   double sl        = JsonGetDouble(obj, "stopLoss");
   double tp        = JsonGetDouble(obj, "takeProfit");
   ulong  ticket    = (ulong)JsonGetLong(obj, "targetTicket");
   string comment   = JsonGetString(obj, "comment");

   if(StringLen(commandId) == 0 || StringLen(action) == 0)
      return;

   if(TerminalInfoInteger(TERMINAL_TRADE_ALLOWED) == 0
      || MQLInfoInteger(MQL_TRADE_ALLOWED) == 0
      || AccountInfoInteger(ACCOUNT_TRADE_EXPERT) == 0)
   {
      PostCommandResult(commandId, false, 10027, 0, 0.0, "Algo Trading is disabled in MT5 or by broker.");
      return;
   }

   bool   ok      = false;
   int    retcode = 0;
   ulong  outTkt  = 0;
   double outPx   = 0.0;
   string errMsg  = "";

   if(action == "MODIFY_POSITION")
   {
      if(!PositionSelectByTicket(ticket))
      {
         PostCommandResult(commandId, false, 10036, 0, 0.0, "Position ticket not found.");
         return;
      }
      string psym = PositionGetString(POSITION_SYMBOL);
      int digits = (int)SymbolInfoInteger(psym, SYMBOL_DIGITS);
      double nsl = (sl > 0.0) ? NormalizeDouble(sl, digits) : 0.0;
      double ntp = (tp > 0.0) ? NormalizeDouble(tp, digits) : 0.0;
      ok = g_trade.PositionModify(ticket, nsl, ntp);
      retcode = (int)g_trade.ResultRetcode();
      outTkt = ticket;
      errMsg = g_trade.ResultRetcodeDescription();
   }
   else if(action == "CLOSE_POSITION")
   {
      if(!PositionSelectByTicket(ticket))
      {
         PostCommandResult(commandId, false, 10036, 0, 0.0, "Position ticket not found.");
         return;
      }
      string psym = PositionGetString(POSITION_SYMBOL);
      g_trade.SetTypeFillingBySymbol(psym);
      double fullVol = PositionGetDouble(POSITION_VOLUME);
      if(volume > 0.0 && volume < fullVol)
      {
         double partVol = NormalizeVolume(psym, volume);
         ok = g_trade.PositionClosePartial(ticket, partVol, InpDeviationPoints);
      }
      else
      {
         ok = g_trade.PositionClose(ticket, InpDeviationPoints);
      }
      retcode = (int)g_trade.ResultRetcode();
      outTkt  = g_trade.ResultDeal() > 0 ? g_trade.ResultDeal() : g_trade.ResultOrder();
      outPx   = g_trade.ResultPrice();
      errMsg  = g_trade.ResultRetcodeDescription();
   }
   else if(action == "CANCEL_ORDER")
   {
      ok = g_trade.OrderDelete(ticket);
      retcode = (int)g_trade.ResultRetcode();
      outTkt  = ticket;
      errMsg  = g_trade.ResultRetcodeDescription();
   }
   else
   {
      if(!SymbolSelect(symbol, true))
      {
         PostCommandResult(commandId, false, 10014, 0, 0.0, "Symbol not available in Market Watch: " + symbol);
         return;
      }

      g_trade.SetTypeFillingBySymbol(symbol);
      int digits = (int)SymbolInfoInteger(symbol, SYMBOL_DIGITS);
      double normVol = NormalizeVolume(symbol, volume);
      if(normVol <= 0.0)
      {
         PostCommandResult(commandId, false, 10014, 0, 0.0, "Invalid normalized volume for " + symbol);
         return;
      }
      double nsl = (sl > 0.0) ? NormalizeDouble(sl, digits) : 0.0;
      double ntp = (tp > 0.0) ? NormalizeDouble(tp, digits) : 0.0;
      double npx = (price > 0.0) ? NormalizeDouble(price, digits) : 0.0;

      if(action == "MARKET_BUY")
         ok = g_trade.Buy(normVol, symbol, 0.0, nsl, ntp, comment);
      else if(action == "MARKET_SELL")
         ok = g_trade.Sell(normVol, symbol, 0.0, nsl, ntp, comment);
      else if(action == "BUY_LIMIT")
         ok = g_trade.BuyLimit(normVol, npx, symbol, nsl, ntp, ORDER_TIME_GTC, 0, comment);
      else if(action == "SELL_LIMIT")
         ok = g_trade.SellLimit(normVol, npx, symbol, nsl, ntp, ORDER_TIME_GTC, 0, comment);
      else if(action == "BUY_STOP")
         ok = g_trade.BuyStop(normVol, npx, symbol, nsl, ntp, ORDER_TIME_GTC, 0, comment);
      else if(action == "SELL_STOP")
         ok = g_trade.SellStop(normVol, npx, symbol, nsl, ntp, ORDER_TIME_GTC, 0, comment);
      else
      {
         PostCommandResult(commandId, false, 10013, 0, 0.0, "Unsupported action: " + action);
         return;
      }

      retcode = (int)g_trade.ResultRetcode();
      outTkt  = g_trade.ResultOrder() > 0 ? g_trade.ResultOrder() : g_trade.ResultDeal();
      outPx   = g_trade.ResultPrice();
      errMsg  = g_trade.ResultRetcodeDescription();
   }

   bool executed = ok && (retcode == TRADE_RETCODE_DONE || retcode == TRADE_RETCODE_PLACED || retcode == TRADE_RETCODE_DONE_PARTIAL);
   PostCommandResult(commandId, executed, retcode, outTkt, outPx, executed ? "" : errMsg);
   g_pendingSync = true;
}

//+------------------------------------------------------------------+
//| POST command execution outcome back to .NET                      |
//+------------------------------------------------------------------+
void PostCommandResult(string commandId, bool success, int retcode, ulong ticket, double execPrice, string errMsg)
{
   string json = "{";
   json += "\"success\":" + (success ? "true" : "false");
   json += ",\"retcode\":" + IntegerToString(retcode);
   json += ",\"ticket\":" + (ticket > 0 ? IntegerToString((long)ticket) : "null");
   json += ",\"executedPrice\":" + (execPrice > 0.0 ? DoubleToString(execPrice, 6) : "null");
   json += ",\"errorMessage\":\"" + JsonEscape(errMsg) + "\"";
   json += "}";

   string resp = "";
   int status = HttpRequest("POST", g_baseUrl + "/api/mt5/commands/" + commandId + "/result", json, resp);
   if(status < 200 || status >= 300)
   {
      Print("TradingClubBridge: Failed to post result for ", commandId, " HTTP=", status);
   }
}

//+------------------------------------------------------------------+
//| Low-level WebRequest wrapper with Bearer API key                 |
//+------------------------------------------------------------------+
int HttpRequest(string method, string url, string body, string &responseBody)
{
   char post[];
   char result[];
   string headers = "Authorization: Bearer " + InpApiKey + "\r\nContent-Type: application/json\r\n";
   string respHeaders = "";

   if(StringLen(body) > 0)
   {
      int len = StringToCharArray(body, post, 0, WHOLE_ARRAY, CP_UTF8);
      if(len > 0)
         ArrayResize(post, len - 1);
   }

   ResetLastError();
   int httpStatus = WebRequest(method, url, headers, InpTimeoutMs, post, result, respHeaders);
   if(httpStatus == -1)
   {
      int err = GetLastError();
      if(err == 5203 || err == 4014)
      {
         Print("TradingClubBridge: WebRequest blocked (error ", err, "). Add ", g_baseUrl,
               " under Tools -> Options -> Expert Advisors -> Allow WebRequest for listed URL.");
      }
      else
      {
         Print("TradingClubBridge: WebRequest error ", err, " for ", method, " ", url);
      }
      return -1;
   }

   responseBody = CharArrayToString(result, 0, WHOLE_ARRAY, CP_UTF8);
   return httpStatus;
}

//+------------------------------------------------------------------+
//| Error handling & exponential backoff                             |
//+------------------------------------------------------------------+
void HandleHttpFailure(string op, int status)
{
   if(status == 401 || status == 403)
   {
      Print("TradingClubBridge: Invalid or revoked API key (HTTP ", status, ") during ", op, ". Pausing 60s.");
      g_backoffUntil = TimeLocal() + 60;
      return;
   }

   g_failureCount++;
   int delay = (int)MathMin(60, MathPow(2, MathMin(6, g_failureCount)));
   g_backoffUntil = TimeLocal() + delay;
   Print("TradingClubBridge: ", op, " failed (HTTP ", status, "). Backing off ", delay, "s.");
}

void ResetBackoff()
{
   g_failureCount = 0;
   g_backoffUntil = 0;
}

//+------------------------------------------------------------------+
//| Volume, GMT offset, ISO formatting & JSON helpers                |
//+------------------------------------------------------------------+
double NormalizeVolume(string symbol, double volume)
{
   double minVol  = SymbolInfoDouble(symbol, SYMBOL_VOLUME_MIN);
   double maxVol  = SymbolInfoDouble(symbol, SYMBOL_VOLUME_MAX);
   double stepVol = SymbolInfoDouble(symbol, SYMBOL_VOLUME_STEP);
   if(stepVol <= 0.0) stepVol = 0.01;
   if(minVol <= 0.0)  minVol  = stepVol;
   if(maxVol <= 0.0)  maxVol  = 100.0;

   double clamped = MathMax(minVol, MathMin(maxVol, volume));
   double steps = MathFloor((clamped + 1e-9) / stepVol);
   return NormalizeDouble(steps * stepVol, 4);
}

int ServerGmtOffsetSeconds()
{
   datetime srv = TimeTradeServer();
   datetime gmt = TimeGMT();
   if(srv <= 0 || gmt <= 0)
      return 0;
   long diff = (long)(srv - gmt);
   return (int)(MathRound((double)diff / 900.0) * 900.0);
}

string FormatIsoUtc(datetime dt)
{
   MqlDateTime parts;
   TimeToStruct(dt, parts);
   return StringFormat("%04d-%02d-%02dT%02d:%02d:%02dZ",
                       parts.year, parts.mon, parts.day, parts.hour, parts.min, parts.sec);
}

string TrimTrailingSlash(string s)
{
   string out = s;
   while(StringLen(out) > 0 && StringSubstr(out, StringLen(out) - 1, 1) == "/")
      out = StringSubstr(out, 0, StringLen(out) - 1);
   return out;
}

string JsonEscape(string s)
{
   string out = "";
   int len = StringLen(s);
   for(int i = 0; i < len; i++)
   {
      ushort ch = StringGetCharacter(s, i);
      if(ch == '\\') out += "\\\\";
      else if(ch == '"') out += "\\\"";
      else if(ch == '\n') out += "\\n";
      else if(ch == '\r') out += "\\r";
      else if(ch == '\t') out += "\\t";
      else if(ch >= 32) out += ShortToString(ch);
   }
   return out;
}

int FindMatchingBrace(string s, int openIdx)
{
   int depth = 0;
   bool inString = false;
   int len = StringLen(s);
   for(int i = openIdx; i < len; i++)
   {
      ushort ch = StringGetCharacter(s, i);
      if(ch == '"' && (i == 0 || StringGetCharacter(s, i - 1) != '\\'))
         inString = !inString;
      if(inString)
         continue;
      if(ch == '{') depth++;
      else if(ch == '}')
      {
         depth--;
         if(depth == 0)
            return i;
      }
   }
   return -1;
}

string JsonFindValueStart(string obj, string key)
{
   string token = "\"" + key + "\":";
   int idx = StringFind(obj, token);
   if(idx < 0)
      return "";
   int start = idx + StringLen(token);
   while(start < StringLen(obj))
   {
      ushort ch = StringGetCharacter(obj, start);
      if(ch != ' ' && ch != '\t' && ch != '\r' && ch != '\n')
         break;
      start++;
   }
   return StringSubstr(obj, start);
}

string JsonGetString(string obj, string key)
{
   string rest = JsonFindValueStart(obj, key);
   if(StringLen(rest) == 0 || StringSubstr(rest, 0, 1) != "\"")
      return "";
   string out = "";
   int len = StringLen(rest);
   for(int i = 1; i < len; i++)
   {
      ushort ch = StringGetCharacter(rest, i);
      if(ch == '\\' && i + 1 < len)
      {
         i++;
         ushort next = StringGetCharacter(rest, i);
         if(next == 'n') out += "\n";
         else if(next == 'r') out += "\r";
         else if(next == 't') out += "\t";
         else out += ShortToString(next);
         continue;
      }
      if(ch == '"')
         break;
      out += ShortToString(ch);
   }
   return out;
}

double JsonGetDouble(string obj, string key)
{
   string rest = JsonFindValueStart(obj, key);
   if(StringLen(rest) == 0 || StringFind(rest, "null") == 0)
      return 0.0;
   return StringToDouble(rest);
}

long JsonGetLong(string obj, string key)
{
   string rest = JsonFindValueStart(obj, key);
   if(StringLen(rest) == 0 || StringFind(rest, "null") == 0)
      return 0;
   return StringToInteger(rest);
}
//+------------------------------------------------------------------+
