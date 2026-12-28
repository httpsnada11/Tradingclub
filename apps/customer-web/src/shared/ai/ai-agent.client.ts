import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiClient } from '../http/api-client';

export interface DataProvenanceDto {
  source_system: string;
  calculation_version: string;
  data_as_of_utc: string;
  is_stale: boolean;
  sample_size: number;
}

export interface MarketBriefingPayload {
  task_id?: string;
  symbol?: string;
  window_label?: string;
  reply?: string;
  regime_summary?: string;
  bullish_drivers?: string[];
  bearish_drivers?: string[];
  macro_risk_note?: string | null;
  highlights?: string[];
  provenance?: DataProvenanceDto;
  model_version?: string;
  market_fact_packet?: {
    symbol: string;
    regime: string;
    source_attributions: string[];
    data_as_of_utc: string;
    is_stale: boolean;
  };
}

export interface AiTaskResponse {
  task_id: string;
  tenant_id: string;
  user_id: string;
  correlation_id: string;
  status: 'completed' | 'awaiting_approval' | 'degraded_unavailable' | 'failed';
  output_payload: MarketBriefingPayload | Record<string, unknown> | null;
  provenance: DataProvenanceDto | null;
  model_version: string;
  cache_hit: boolean;
  total_tokens: number;
  estimated_cost_usd: string;
  error_code: string | null;
}

export interface AiTaskHistoryItem {
  taskId: string;
  workflow: string;
  status: string;
  modelVersion: string | null;
  cacheHit: boolean;
  totalTokens: number;
  estimatedCostUsd: number;
  errorCode: string | null;
  createdAtUtc: string;
  completedAtUtc: string | null;
  resultJson: string | null;
}

export interface AiTaskHistoryResponse {
  tasks: AiTaskHistoryItem[];
}

export interface SubmitMarketBriefRequest {
  symbol: string;
  targetDate?: string;
  dateFrom?: string;
  dateTo?: string;
  currencies?: string;
  impact?: string;
  userQuery?: string;
  chatMode?: boolean;
}

@Injectable({ providedIn: 'root' })
export class AiAgentApiClient {
  private readonly api = inject(ApiClient);
  private readonly base = '/ai-agent';

  checkHealth(): Observable<{ status: string; checks?: Record<string, string> }> {
    return this.api.get(`${this.base}/health`);
  }

  runMarketContext(req: SubmitMarketBriefRequest): Observable<AiTaskResponse> {
    const contextRef: Record<string, unknown> = {
      symbol: req.symbol.trim().toUpperCase() || 'XAUUSD',
      timeframe: 'H1',
    };
    if (req.targetDate) {
      contextRef['target_date'] = req.targetDate;
    }
    if (req.dateFrom) {
      contextRef['date_from'] = req.dateFrom;
    }
    if (req.dateTo) {
      contextRef['date_to'] = req.dateTo;
    }
    if (req.currencies && req.currencies !== 'all') {
      contextRef['currencies'] = req.currencies.toUpperCase();
    }
    if (req.impact && req.impact !== 'all') {
      contextRef['impact'] = req.impact.toLowerCase();
    }
    if (req.userQuery && req.userQuery.trim()) {
      contextRef['user_query'] = req.userQuery.trim();
    }
    if (req.chatMode) {
      contextRef['chat_mode'] = true;
    }
    return this.api.post<AiTaskResponse>(`${this.base}/tasks`, {
      workflow: 'market_context',
      contextRef,
    });
  }

  getTaskHistory(take = 12): Observable<AiTaskHistoryResponse> {
    return this.api.get<AiTaskHistoryResponse>(`${this.base}/tasks`, { take });
  }
}
