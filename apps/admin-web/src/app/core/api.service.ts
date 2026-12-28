import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';

export interface AiOpsOverview {
  ai_ready: boolean;
  ai_health_status_code: number;
  ai_health?: { status?: string; checks?: Record<string, string> } | null;
  runtime?: {
    kill_switch_enabled: boolean;
    default_provider: string;
    ollama_model: string;
    daily_user_token_limit: number;
    totals: {
      runs_24h: number;
      completed_24h: number;
      failed_24h: number;
      input_tokens_24h: number;
      output_tokens_24h: number;
      cost_usd_24h: string;
      avg_latency_ms_24h: number;
    };
    by_workflow: Array<{
      workflow: string;
      provider: string;
      model_name: string;
      runs: number;
      completed: number;
      total_tokens: number;
      cost_usd: string;
      avg_latency_ms: number;
    }>;
  } | null;
  tradingclub_tasks_24h: {
    total: number;
    completed: number;
    failed: number;
    cache_hits: number;
    cache_hit_rate_pct: number;
    success_rate_pct: number;
    total_tokens: number;
    estimated_cost_usd: number;
  };
}

export interface AiOpsTaskRow {
  taskId: string;
  userId: string;
  workflow: string;
  status: string;
  modelVersion: string | null;
  cacheHit: boolean;
  totalTokens: number;
  estimatedCostUsd: number;
  errorCode: string | null;
  createdAtUtc: string;
  completedAtUtc: string | null;
}

export interface AdminMt5Account {
  id: string;
  userId: string;
  nickname: string;
  apiKeyPrefix: string;
  accountLogin: number | null;
  brokerServer: string | null;
  accountType: 'Demo' | 'Real';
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
  status: 'Running' | 'Stale' | 'Offline';
  lastHeartbeatAtUtc: string | null;
  createdAtUtc: string;
}

@Injectable({ providedIn: 'root' })
export class ApiService {
  private readonly base = '/api';
  constructor(private http: HttpClient) {}

  getOverview(): Observable<any> {
    return this.http.get(`${this.base}/admin/overview`);
  }

  getAiOpsOverview(): Observable<AiOpsOverview> {
    return this.http.get<AiOpsOverview>(`${this.base}/admin/ai-ops/overview`);
  }

  getAiOpsTasks(take = 30): Observable<{ tasks: AiOpsTaskRow[] }> {
    return this.http.get<{ tasks: AiOpsTaskRow[] }>(`${this.base}/admin/ai-ops/tasks`, {
      params: { take: String(take) },
    });
  }

  setAiKillSwitch(enabled: boolean): Observable<{ enabled: boolean }> {
    return this.http.post<{ enabled: boolean }>(`${this.base}/admin/ai-ops/kill-switch`, {
      enabled,
    });
  }

  getAdminMt5Accounts(): Observable<{ accounts: AdminMt5Account[] }> {
    return this.http.get<{ accounts: AdminMt5Account[] }>(`${this.base}/admin/mt5/accounts`);
  }
}
