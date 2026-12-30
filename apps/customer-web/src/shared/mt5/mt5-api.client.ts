import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';
import { ApiClient } from '../http/api-client';

export type Mt5Status = 'Running' | 'Stale' | 'Offline';
export type Mt5AccountType = 'Demo' | 'Real';
export type TradeAction =
  | 'MARKET_BUY'
  | 'MARKET_SELL'
  | 'BUY_LIMIT'
  | 'SELL_LIMIT'
  | 'BUY_STOP'
  | 'SELL_STOP'
  | 'MODIFY_POSITION'
  | 'CLOSE_POSITION'
  | 'CANCEL_ORDER';

export interface Mt5AccountDto {
  id: string;
  nickname: string;
  apiKeyPrefix: string;
  accountLogin: number | null;
  brokerServer: string | null;
  accountType: Mt5AccountType;
  currency: string;
  leverage: number;
  balance: number;
  equity: number;
  margin: number;
  freeMargin: number;
  floatingProfit: number;
  isActive: boolean;
  terminalConnected: boolean;
  tradeAllowed: boolean;
  maxLotSize: number;
  status: Mt5Status;
  lastHeartbeatAtUtc: string | null;
  createdAtUtc: string;
}

export interface PairingKeyResponse {
  account: Mt5AccountDto;
  apiKey: string;
  webRequestUrl: string;
  bridgeDownloadUrl: string;
}

export interface OpenPositionDto {
  id: string;
  ticket: number;
  symbol: string;
  positionType: string;
  volume: number;
  priceOpen: number;
  stopLoss: number | null;
  takeProfit: number | null;
  priceCurrent: number;
  swap: number;
  profit: number;
  comment: string | null;
  openedAtUtc: string;
}

export interface PendingOrderDto {
  id: string;
  ticket: number;
  symbol: string;
  orderType: string;
  volume: number;
  priceOpen: number;
  stopLoss: number | null;
  takeProfit: number | null;
  priceCurrent: number;
  comment: string | null;
  placedAtUtc: string;
}

export interface SymbolQuoteDto {
  symbol: string;
  bid: number;
  ask: number;
  spreadPoints: number;
  digits: number;
  updatedAtUtc: string;
}

export interface PreTradeTiltRiskDto {
  level: 'none' | 'caution' | 'high';
  consecutiveLosses: number;
  minutesSinceLastLoss: number | null;
  medianLot: number | null;
  isLotEscalated: boolean;
  reasons: string[];
}

export interface ClosedTradeDto {
  tradeId: string;
  positionId: number;
  symbol: string;
  direction: 'LONG' | 'SHORT';
  openedAtUtc: string;
  closedAtUtc: string;
  lotSize: number;
  entryPrice: number;
  exitPrice: number;
  netPnl: number;
  rMultiple: number;
  hadStopLoss: boolean;
  comment: string | null;
}

export interface TradeCommandDto {
  id: string;
  clientOrderId: string;
  mt5AccountId: string;
  action: TradeAction | string;
  symbol: string;
  volume: number | null;
  price: number | null;
  stopLoss: number | null;
  takeProfit: number | null;
  targetTicket: number | null;
  comment: string | null;
  status: 'Pending' | 'Sent' | 'Executed' | 'Failed' | 'Expired';
  mt5Retcode: number | null;
  mt5Ticket: number | null;
  executedPrice: number | null;
  errorMessage: string | null;
  createdAtUtc: string;
  completedAtUtc: string | null;
}

export interface MarketBarDto {
  timeUtc: string;
  open: number;
  high: number;
  low: number;
  close: number;
  volume: number;
}

export interface Mt5OverviewDto {
  account: Mt5AccountDto;
  totalRealizedPnl: number;
  closedTradesCount: number;
  winRatePct: number;
  profitFactor: number | null;
  openPositions: OpenPositionDto[];
  pendingOrders: PendingOrderDto[];
  quotes: SymbolQuoteDto[];
  tiltWarning: PreTradeTiltRiskDto;
  closedTrades: ClosedTradeDto[];
  recentCommands: TradeCommandDto[];
}

export interface PlaceOrderPayload {
  clientOrderId: string;
  action: TradeAction;
  symbol: string;
  volume?: number | null;
  price?: number | null;
  stopLoss?: number | null;
  takeProfit?: number | null;
  targetTicket?: number | null;
  comment?: string | null;
  confirmLive?: boolean;
}

export interface JournalCoachCard {
  category: string;
  headline: string;
  evidence_summary: string;
  supporting_metric: string;
}

export type CopilotMode = 'chart_analysis' | 'pre_trade_check' | 'position_review' | 'chat';
export type TradeVerdict = 'CLEAR' | 'CAUTION' | 'AVOID';

export interface ChartLevelDto {
  kind: 'support' | 'resistance' | 'vwap' | 'suggested_sl' | 'suggested_tp';
  price: string | number;
  label: string;
}

export interface NewsAlertDto {
  title: string;
  currency: string;
  impact: string;
  starts_at_utc: string;
  minutes_away: number;
  severity: 'blackout' | 'caution';
}

export interface ProposedOrderDraftDto {
  action: Exclude<TradeAction, 'MODIFY_POSITION' | 'CLOSE_POSITION' | 'CANCEL_ORDER'>;
  symbol: string;
  suggested_volume: string | number;
  entry_price: string | number | null;
  stop_loss: string | number | null;
  take_profit: string | number | null;
  risk_pct_of_equity: string | number | null;
  risk_reward_ratio: string | number | null;
  is_estimated_pip_value: boolean;
  rationale: string;
}

export interface TradeCopilotOutput {
  task_id: string;
  mode: CopilotMode;
  symbol: string;
  verdict: TradeVerdict;
  summary: string;
  bullet_points: string[];
  risk_note: string | null;
  reason_codes: string[];
  market_regime: string;
  atr_percentile: number;
  trend_efficiency: number;
  rvol: number;
  levels: ChartLevelDto[];
  news_alerts: NewsAlertDto[];
  position_alerts: string[];
  proposed_order: ProposedOrderDraftDto | null;
  risk_metrics: Record<string, unknown>;
  advisory_notice: string;
}

export interface TradeCopilotRequest {
  mode: CopilotMode;
  symbol?: string;
  prompt?: string;
  riskPct?: number;
  orderDraft?: {
    action: string;
    symbol: string;
    volume?: number | null;
    price?: number | null;
    stopLoss?: number | null;
    takeProfit?: number | null;
  };
}

export interface TradeCopilotApiResponse {
  status: string;
  output_payload?: TradeCopilotOutput | null;
  error_code?: string | null;
}

export interface JournalCoachApiResponse {
  status: string;
  output_payload?: {
    cards?: JournalCoachCard[];
    coverage_warning?: string | null;
    fact_packet?: Record<string, unknown>;
  } | null;
  error_code?: string | null;
}

@Injectable({ providedIn: 'root' })
export class Mt5ApiClient {
  private readonly api = inject(ApiClient);
  private readonly base = '/accounts/mt5';

  listAccounts(): Observable<{ accounts: Mt5AccountDto[] }> {
    return this.api.get<{ accounts: Mt5AccountDto[] }>(this.base);
  }

  createPairingKey(nickname?: string): Observable<PairingKeyResponse> {
    return this.api.post<PairingKeyResponse>(`${this.base}/pairing-key`, { nickname });
  }

  activate(id: string): Observable<Mt5AccountDto> {
    return this.api.post<Mt5AccountDto>(`${this.base}/${id}/activate`, {});
  }

  update(
    id: string,
    payload: { nickname?: string; maxLotSize?: number; rotateKey?: boolean },
  ): Observable<{ account: Mt5AccountDto; apiKey: string | null }> {
    return this.api.patch<{ account: Mt5AccountDto; apiKey: string | null }>(`${this.base}/${id}`, payload);
  }

  disconnect(id: string): Observable<{ disconnected: boolean; accountId: string }> {
    return this.api.delete<{ disconnected: boolean; accountId: string }>(`${this.base}/${id}`);
  }

  getOverview(id: string): Observable<Mt5OverviewDto> {
    return this.api.get<Mt5OverviewDto>(`${this.base}/${id}/overview`);
  }

  placeOrder(id: string, payload: PlaceOrderPayload): Observable<TradeCommandDto> {
    return this.api.post<TradeCommandDto>(`${this.base}/${id}/orders`, payload);
  }

  getOrderStatus(id: string, commandId: string): Observable<TradeCommandDto> {
    return this.api.get<TradeCommandDto>(`${this.base}/${id}/orders/${commandId}`);
  }

  getBars(id: string, symbol: string, timeframe = 'H1', limit = 100): Observable<{ symbol: string; timeframe: string; bars: MarketBarDto[] }> {
    const qs = `symbol=${encodeURIComponent(symbol.toUpperCase())}&timeframe=${encodeURIComponent(timeframe)}&limit=${limit}`;
    return this.api.get<{ symbol: string; timeframe: string; bars: MarketBarDto[] }>(`${this.base}/${id}/bars?${qs}`);
  }

  riskCheck(id: string, volume?: number): Observable<PreTradeTiltRiskDto> {
    const qs = volume && volume > 0 ? `?volume=${encodeURIComponent(String(volume))}` : '';
    return this.api.get<PreTradeTiltRiskDto>(`${this.base}/${id}/risk-check${qs}`);
  }

  runTradeCopilot(id: string, payload: TradeCopilotRequest): Observable<TradeCopilotApiResponse> {
    return this.api.post<TradeCopilotApiResponse>(`${this.base}/${id}/copilot`, payload);
  }

  analyzeAccount(id: string, periodDays?: number): Observable<JournalCoachApiResponse> {
    return this.api.post<JournalCoachApiResponse>(
      `${this.base}/${id}/analyze`,
      periodDays ? { periodDays } : {},
    );
  }

  downloadBridge(): Observable<Blob> {
    return this.api.getBlob(`${this.base}/bridge/download`).pipe(map((r) => r.body ?? new Blob()));
  }
}
