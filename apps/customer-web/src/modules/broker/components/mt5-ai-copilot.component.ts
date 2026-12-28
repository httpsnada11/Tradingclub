import { CommonModule } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  ChartLevelDto,
  CopilotMode,
  Mt5ApiClient,
  ProposedOrderDraftDto,
  TradeCopilotOutput,
} from '../../../shared/mt5/mt5-api.client';
import { IconComponent } from '../../../shared/ui/icon/icon.component';

export interface TicketDraftSnapshot {
  action: string;
  symbol: string;
  volume: number;
  price: number | null;
  stopLoss: number | null;
  takeProfit: number | null;
}

@Component({
  selector: 'app-mt5-ai-copilot',
  standalone: true,
  imports: [CommonModule, FormsModule, IconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <aside class="cop-panel" aria-label="AI Trading Copilot">
      <header class="cop-hd">
        <div class="cop-title">
          <app-icon name="sparkles" [size]="14" />
          <strong>AI Copilot</strong>
          <span class="sym-pill">{{ symbol() }}</span>
        </div>
        <button type="button" class="icon-x" (click)="closed.emit()" aria-label="Close AI Copilot">×</button>
      </header>

      <div class="cop-chips">
        <button type="button" [disabled]="loading()" (click)="run('chart_analysis')">Analyze Chart</button>
        <button type="button" [disabled]="loading()" (click)="run('pre_trade_check')">Check Order</button>
        <button type="button" [disabled]="loading()" (click)="run('position_review')">Open Risk</button>
      </div>

      <label class="risk-row">
        <span>Target Risk %</span>
        <input
          type="number"
          step="0.1"
          min="0.1"
          max="5"
          [ngModel]="riskPct()"
          (ngModelChange)="riskPct.set(+$event || 1)"
        />
      </label>

      <div class="cop-body">
        @if (loading()) {
          <div class="state-box">
            <span class="spin"></span>
            <span>Computing regime, levels &amp; risk checks…</span>
          </div>
        } @else if (error()) {
          <div class="err-box">{{ error() }}</div>
        } @else if (result(); as r) {
          <div class="res-card">
            <div class="res-top">
              <span class="verdict" [attr.data-v]="r.verdict">{{ r.verdict }}</span>
              <span class="mode-lbl">{{ r.market_regime.replaceAll('_', ' ') }}</span>
            </div>

            <p class="summary">{{ r.summary }}</p>

            @if (r.bullet_points.length > 0) {
              <ul class="bullets">
                @for (b of r.bullet_points; track b) {
                  <li>{{ b }}</li>
                }
              </ul>
            }

            <div class="pills">
              <span>ATR {{ r.atr_percentile }}%</span>
              <span>Eff {{ r.trend_efficiency }}</span>
              <span>RVOL {{ r.rvol }}×</span>
              @if (r.proposed_order?.risk_reward_ratio) {
                <span>R:R 1:{{ r.proposed_order!.risk_reward_ratio }}</span>
              }
              @if (r.proposed_order?.suggested_volume) {
                <span>Safe {{ r.proposed_order!.suggested_volume }} lot</span>
              }
            </div>

            @if (r.news_alerts.length > 0) {
              <div class="news-strip" [class.blackout]="r.news_alerts[0].severity === 'blackout'">
                <strong>{{ r.news_alerts[0].severity === 'blackout' ? 'News Blackout:' : 'Upcoming Event:' }}</strong>
                {{ r.news_alerts[0].currency }} {{ r.news_alerts[0].title }} ({{ r.news_alerts[0].minutes_away }}m)
              </div>
            }

            @if (r.position_alerts.length > 0) {
              <div class="pos-alerts">
                @for (pa of r.position_alerts; track pa) {
                  <div>• {{ pa }}</div>
                }
              </div>
            }

            @if (r.risk_note) {
              <p class="risk-note">{{ r.risk_note }}</p>
            }

            <div class="res-actions">
              @if (r.levels.length > 0) {
                <button type="button" class="act-btn" (click)="plotLevels.emit(r.levels)">
                  Plot {{ r.levels.length }} Levels
                </button>
              }
              @if (r.proposed_order; as draft) {
                <button type="button" class="act-btn primary" (click)="applyDraft.emit(draft)">
                  Apply Draft to Ticket
                </button>
              }
            </div>

            <div class="adv-note">{{ r.advisory_notice }}</div>
          </div>
        } @else {
          <div class="empty-cop">
            <p>Deterministic quant checks + concise AI insight grounded in your live MT5 bars, quotes, positions &amp; macro calendar.</p>
            <span>Orders are never placed automatically.</span>
          </div>
        }
      </div>

      <form class="cop-input" (ngSubmit)="askChat()">
        <input
          type="text"
          name="prompt"
          [(ngModel)]="promptText"
          placeholder="Ask about {{ symbol() }} or risk…"
          [disabled]="loading()"
        />
        <button type="submit" [disabled]="loading() || !promptText.trim()">Ask</button>
      </form>
    </aside>
  `,
  styles: [
    `
      .cop-panel{display:flex;flex-direction:column;height:100%;background:var(--bg-surface);border:1px solid var(--border-subtle);border-radius:var(--radius-md);overflow:hidden}
      .cop-hd{display:flex;justify-content:space-between;align-items:center;padding:9px 11px;border-bottom:1px solid var(--border-subtle);background:var(--bg-elevated)}
      .cop-title{display:flex;align-items:center;gap:6px;font-size:12px}
      .sym-pill{font-size:10px;font-weight:800;padding:1px 6px;border-radius:4px;background:color-mix(in srgb,var(--accent) 14%,transparent);color:var(--accent)}
      .icon-x{border:0;background:transparent;color:var(--text-secondary);font-size:18px;line-height:1;cursor:pointer;padding:0 2px}
      .cop-chips{display:grid;grid-template-columns:repeat(3,1fr);gap:5px;padding:8px 10px 4px}
      .cop-chips button{border:1px solid var(--border-subtle);background:var(--bg-elevated);color:var(--text-primary);font-size:10.5px;font-weight:700;padding:6px 4px;border-radius:5px;cursor:pointer}
      .cop-chips button:hover:not(:disabled){border-color:var(--accent);color:var(--accent)}
      .cop-chips button:disabled{opacity:.5;cursor:wait}
      .risk-row{display:flex;justify-content:space-between;align-items:center;padding:4px 10px 8px;font-size:10.5px;color:var(--text-secondary);border-bottom:1px solid var(--border-subtle)}
      .risk-row input{width:64px;height:24px;padding:0 6px;border-radius:4px;border:1px solid var(--border-subtle);background:var(--bg-elevated);color:var(--text-primary);font-size:11px;text-align:right}
      .cop-body{flex:1;overflow-y:auto;padding:10px;display:flex;flex-direction:column;gap:8px;min-height:220px}
      .state-box{display:flex;align-items:center;gap:8px;font-size:11.5px;color:var(--text-secondary);padding:12px 4px}
      .spin{width:14px;height:14px;border:2px solid var(--border-subtle);border-top-color:var(--accent);border-radius:50%;animation:sp .8s linear infinite}
      @keyframes sp{to{transform:rotate(360deg)}}
      .err-box{font-size:11.5px;color:#dc2626;padding:9px;border-radius:6px;background:#dc262618;border:1px solid #dc262655}
      .empty-cop{display:flex;flex-direction:column;gap:6px;font-size:11.5px;color:var(--text-secondary);padding:8px 2px;line-height:1.45}
      .empty-cop p{margin:0}.empty-cop span{font-size:10.5px;color:var(--text-muted)}
      .res-card{display:flex;flex-direction:column;gap:8px}
      .res-top{display:flex;justify-content:space-between;align-items:center;gap:6px}
      .verdict{padding:2px 8px;border-radius:999px;font-size:10px;font-weight:800;letter-spacing:.04em}
      .verdict[data-v='CLEAR']{background:#16a34a24;color:#16a34a}
      .verdict[data-v='CAUTION']{background:#d9770626;color:#d97706}
      .verdict[data-v='AVOID']{background:#dc262624;color:#dc2626}
      .mode-lbl{font-size:10px;font-weight:700;color:var(--text-muted);text-transform:uppercase}
      .summary{margin:0;font-size:12px;line-height:1.45;color:var(--text-primary)}
      .bullets{margin:0;padding-left:16px;font-size:11.5px;color:var(--text-secondary);display:flex;flex-direction:column;gap:3px}
      .pills{display:flex;flex-wrap:wrap;gap:4px}
      .pills span{font-size:10px;font-weight:700;padding:2px 6px;border-radius:4px;background:var(--bg-elevated);border:1px solid var(--border-subtle);color:var(--text-secondary)}
      .news-strip{padding:6px 8px;border-radius:5px;font-size:10.5px;background:#f59e0b1f;border:1px solid #f59e0b66;line-height:1.35}
      .news-strip.blackout{background:#dc26261f;border-color:#dc262666}
      .pos-alerts{font-size:11px;color:#d97706;display:flex;flex-direction:column;gap:2px}
      .risk-note{margin:0;font-size:11px;color:var(--text-secondary);font-style:italic}
      .res-actions{display:flex;gap:6px;flex-wrap:wrap}
      .act-btn{flex:1;min-width:110px;height:30px;border-radius:5px;border:1px solid var(--border-subtle);background:var(--bg-elevated);color:var(--text-primary);font-size:11px;font-weight:700;cursor:pointer}
      .act-btn.primary{background:var(--accent);border-color:var(--accent);color:var(--bg-primary)}
      .adv-note{font-size:9.5px;color:var(--text-muted);line-height:1.35;padding-top:4px;border-top:1px solid var(--border-subtle)}
      .cop-input{display:flex;gap:6px;padding:8px 10px;border-top:1px solid var(--border-subtle);background:var(--bg-elevated)}
      .cop-input input{flex:1;height:30px;padding:0 8px;border-radius:5px;border:1px solid var(--border-subtle);background:var(--bg-surface);color:var(--text-primary);font-size:11.5px;min-width:0}
      .cop-input button{height:30px;padding:0 11px;border-radius:5px;border:0;background:var(--accent);color:var(--bg-primary);font-size:11px;font-weight:700;cursor:pointer}
      .cop-input button:disabled{opacity:.5;cursor:not-allowed}
    `,
  ],
})
export class Mt5AiCopilotComponent {
  private readonly api = inject(Mt5ApiClient);

  readonly accountId = input.required<string>();
  readonly symbol = input.required<string>();
  readonly ticketDraft = input.required<TicketDraftSnapshot>();

  readonly closed = output<void>();
  readonly plotLevels = output<ChartLevelDto[]>();
  readonly applyDraft = output<ProposedOrderDraftDto>();

  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly result = signal<TradeCopilotOutput | null>(null);
  protected readonly riskPct = signal(1.0);
  protected promptText = '';

  public run(mode: CopilotMode, prompt?: string): void {
    const id = this.accountId();
    if (!id) return;
    this.loading.set(true);
    this.error.set(null);
    const d = this.ticketDraft();

    this.api
      .runTradeCopilot(id, {
        mode,
        symbol: this.symbol(),
        prompt,
        riskPct: Math.max(0.1, Math.min(5.0, this.riskPct())),
        orderDraft:
          mode === 'pre_trade_check' || mode === 'chat'
            ? {
                action: d.action,
                symbol: d.symbol,
                volume: d.volume,
                price: d.price,
                stopLoss: d.stopLoss,
                takeProfit: d.takeProfit,
              }
            : undefined,
      })
      .subscribe({
        next: (res) => {
          this.loading.set(false);
          const out = res.output_payload ?? null;
          if (!out) {
            this.error.set('AI analysis could not be completed right now.');
            return;
          }
          this.result.set(out);
          if (out.levels?.length) {
            this.plotLevels.emit(out.levels);
          }
        },
        error: (err) => {
          this.loading.set(false);
          this.error.set(err?.error?.message || 'Could not reach AI Trading Copilot.');
        },
      });
  }

  protected askChat(): void {
    const q = this.promptText.trim();
    if (!q) return;
    this.promptText = '';
    this.run('chat', q);
  }
}
