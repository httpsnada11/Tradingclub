export type JournalTab = 'overview' | 'entries' | 'trades' | 'tags';

export type TradeDirection = 'buy' | 'sell';
export type EntryKind = 'trade' | 'review';
export type ReviewPeriod = 'daily' | 'weekly' | 'monthly';
export type TagKind = 'tag' | 'setup';
export type PerformancePeriod = '30d' | '60d' | '90d' | 'custom';

export type JournalValidationErrors = Record<string, string[]>;

export interface UpsertManualTradeRequest {
  symbol: string;
  direction: TradeDirection;
  volume: number;
  openPrice?: number | null;
  closePrice?: number | null;
  openedAtUtc: string;
  closedAtUtc?: string | null;
  realizedPnl?: number | null;
  commission?: number | null;
  swap?: number | null;
  currency?: string | null;
}

export interface ManualTradeDto {
  id: string;
  platform: string;
  source: string;
  symbol: string;
  direction: TradeDirection;
  volume: number;
  openPrice: number | null;
  closePrice: number | null;
  openedAtUtc: string;
  closedAtUtc: string | null;
  realizedPnl: number | null;
  commission: number | null;
  swap: number | null;
  netPnl: number | null;
  currency: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface UpsertJournalEntryRequest {
  entryKind: EntryKind;
  title: string;
  reviewPeriod?: ReviewPeriod | null;
  periodStartUtc?: string | null;
  periodEndUtc?: string | null;
  rating?: number | null;
  summary?: string | null;
}

export interface JournalEntryDto {
  id: string;
  entryKind: EntryKind;
  title: string;
  reviewPeriod: ReviewPeriod | null;
  periodStartUtc: string | null;
  periodEndUtc: string | null;
  rating: number | null;
  summary: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface ReplaceEntryTradesRequest {
  tradeIds: string[];
}

export interface UpsertJournalNoteRequest {
  body: string;
}

export interface JournalNoteDto {
  id: string;
  journalEntryId: string;
  body: string;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface UpsertJournalTagRequest {
  name: string;
  kind: TagKind;
  color?: string | null;
}

export interface JournalTagDto {
  id: string;
  name: string;
  kind: TagKind;
  color: string | null;
  createdAtUtc: string;
}

export interface JournalAttachmentDto {
  id: string;
  journalEntryId: string;
  fileName: string;
  contentType: string;
  sizeBytes: number;
  createdAtUtc: string;
}

export interface CurrencyPerformanceDto {
  currency: string;
  closedCount: number;
  scoredTrades: number;
  unscoredTrades: number;
  winningTrades: number;
  losingTrades: number;
  breakevenTrades: number;
  winRate: number | null;
  totalWinPnl: number;
  totalLossPnl: number;
  totalNetPnl: number;
  averageWin: number | null;
  averageLoss: number | null;
  profitFactor: number | null;
}

export interface SymbolPerformanceDto {
  symbol: string;
  currency: string;
  closedCount: number;
  scoredTrades: number;
  unscoredTrades: number;
  winningTrades: number;
  losingTrades: number;
  breakevenTrades: number;
  winRate: number | null;
  totalWinPnl: number;
  totalLossPnl: number;
  totalNetPnl: number;
  averageWin: number | null;
  averageLoss: number | null;
  profitFactor: number | null;
}

export interface JournalPerformanceSummaryDto {
  fromUtc: string | null;
  toUtc: string | null;
  closedCount: number;
  scoredTrades: number;
  unscoredTrades: number;
  openTrades: number;
  byCurrency: CurrencyPerformanceDto[];
}

export interface TradeListQuery {
  symbol?: string;
  direction?: TradeDirection;
  source?: string;
  limit?: number;
  offset?: number;
}

export interface EntryListQuery {
  entryKind?: EntryKind;
  limit?: number;
  offset?: number;
}

export interface PerformanceQuery {
  period?: PerformancePeriod;
  fromUtc?: string;
  toUtc?: string;
  symbol?: string;
  source?: string;
  currency?: string;
}
