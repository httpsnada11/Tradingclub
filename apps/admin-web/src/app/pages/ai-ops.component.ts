import { CommonModule } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { AiOpsOverview, AiOpsTaskRow, ApiService } from '../core/api.service';

@Component({
  selector: 'app-ai-ops',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="page">
      <div style="display:flex;justify-content:space-between;align-items:center;gap:12px;flex-wrap:wrap;margin-bottom:16px;">
        <div>
          <h1>AI Operations</h1>
          <p class="subtitle">Live health, Redis kill switch, token cost ledger, and recent AI runs (zero mock data).</p>
        </div>
        <div style="display:flex;gap:8px;align-items:center;">
          <button type="button" class="btn" (click)="refresh()" [disabled]="loading()">
            {{ loading() ? 'Refreshing...' : 'Refresh' }}
          </button>
          @if (overview()?.runtime; as rt) {
            <button
              type="button"
              class="btn"
              [style.background]="rt.kill_switch_enabled ? '#1f6f43' : '#b42318'"
              [style.color]="'#fff'"
              [disabled]="toggling()"
              (click)="toggleKillSwitch(!rt.kill_switch_enabled)"
            >
              {{ rt.kill_switch_enabled ? 'Resume AI (Disable Kill Switch)' : 'Pause AI (Kill Switch)' }}
            </button>
          }
        </div>
      </div>

      @if (error()) {
        <div class="card" style="border-color:#b42318;margin-bottom:16px;">
          <div class="note" style="color:#f7768e;">{{ error() }}</div>
        </div>
      }

      @if (overview(); as ov) {
        <div class="grid">
          <div class="card">
            <div class="label">AI Runtime Health</div>
            <div class="value">
              <span class="badge" [ngClass]="ov.ai_ready ? 'success' : 'danger'">
                {{ ov.ai_ready ? 'Ready' : 'Offline' }}
              </span>
            </div>
            <div class="note">
              PG: {{ ov.ai_health?.checks?.['postgres'] || 'n/a' }} ·
              Redis: {{ ov.ai_health?.checks?.['redis'] || 'n/a' }} ·
              MQ: {{ ov.ai_health?.checks?.['rabbitmq'] || 'n/a' }}
            </div>
          </div>

          <div class="card">
            <div class="label">Active Provider / Model</div>
            <div class="value">{{ ov.runtime?.default_provider || 'n/a' }}</div>
            <div class="note">{{ ov.runtime?.ollama_model || 'No runtime metrics yet' }}</div>
          </div>

          <div class="card">
            <div class="label">Global Kill Switch</div>
            <div class="value">
              <span class="badge" [ngClass]="ov.runtime?.kill_switch_enabled ? 'danger' : 'success'">
                {{ ov.runtime?.kill_switch_enabled ? 'PAUSED' : 'Active' }}
              </span>
            </div>
            <div class="note">Daily token limit / user: {{ ov.runtime?.daily_user_token_limit ?? 0 }}</div>
          </div>

          <div class="card">
            <div class="label">24h Tasks (Tradingclub DB)</div>
            <div class="value">{{ ov.tradingclub_tasks_24h.total }}</div>
            <div class="note">
              Success: {{ ov.tradingclub_tasks_24h.success_rate_pct }}% ·
              Failed: {{ ov.tradingclub_tasks_24h.failed }}
            </div>
          </div>

          <div class="card">
            <div class="label">Delta Cache Hit Rate (24h)</div>
            <div class="value">{{ ov.tradingclub_tasks_24h.cache_hit_rate_pct }}%</div>
            <div class="note">{{ ov.tradingclub_tasks_24h.cache_hits }} cache hit(s) at $0</div>
          </div>

          <div class="card">
            <div class="label">24h Token Cost (ai_runtime)</div>
            <div class="value">\${{ ov.runtime?.totals?.cost_usd_24h || '0.000000' }}</div>
            <div class="note">
              Tokens: {{ (ov.runtime?.totals?.input_tokens_24h ?? 0) + (ov.runtime?.totals?.output_tokens_24h ?? 0) }} ·
              Avg latency: {{ ov.runtime?.totals?.avg_latency_ms_24h ?? 0 }}ms
            </div>
          </div>
        </div>

        <div class="card" style="margin-top:16px;">
          <div class="label" style="margin-bottom:10px;">Recent AI Tasks (real DB rows)</div>
          @if (tasks().length === 0) {
            <div class="note">No AI tasks recorded yet.</div>
          } @else {
            <div style="overflow-x:auto;">
              <table style="width:100%;border-collapse:collapse;font-size:13px;">
                <thead>
                  <tr style="text-align:left;border-bottom:1px solid rgba(128,128,128,0.25);">
                    <th style="padding:8px;">Task ID</th>
                    <th style="padding:8px;">Workflow</th>
                    <th style="padding:8px;">Status</th>
                    <th style="padding:8px;">Model</th>
                    <th style="padding:8px;">Cache</th>
                    <th style="padding:8px;">Tokens</th>
                    <th style="padding:8px;">Cost (USD)</th>
                    <th style="padding:8px;">Created (UTC)</th>
                  </tr>
                </thead>
                <tbody>
                  @for (t of tasks(); track t.taskId) {
                    <tr style="border-bottom:1px solid rgba(128,128,128,0.12);">
                      <td style="padding:8px;"><code>{{ t.taskId.slice(0, 14) }}</code></td>
                      <td style="padding:8px;">{{ t.workflow }}</td>
                      <td style="padding:8px;">{{ t.status }}</td>
                      <td style="padding:8px;">{{ t.modelVersion || '—' }}</td>
                      <td style="padding:8px;">{{ t.cacheHit ? 'HIT' : 'MISS' }}</td>
                      <td style="padding:8px;">{{ t.totalTokens }}</td>
                      <td style="padding:8px;">\${{ t.estimatedCostUsd }}</td>
                      <td style="padding:8px;">{{ t.createdAtUtc | date:'short':'UTC' }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }
        </div>
      } @else if (loading()) {
        <div class="card"><div class="note">Loading live AI telemetry...</div></div>
      }
    </div>
  `,
})
export class AiOpsComponent implements OnInit {
  private readonly api = inject(ApiService);

  readonly overview = signal<AiOpsOverview | null>(null);
  readonly tasks = signal<AiOpsTaskRow[]>([]);
  readonly loading = signal(false);
  readonly toggling = signal(false);
  readonly error = signal<string | null>(null);

  ngOnInit(): void {
    this.refresh();
  }

  refresh(): void {
    this.loading.set(true);
    this.error.set(null);
    this.api.getAiOpsOverview().subscribe({
      next: (ov) => {
        this.overview.set(ov);
        this.loading.set(false);
      },
      error: (err) => {
        this.error.set(err?.error?.message || 'Failed to load AI operations status.');
        this.loading.set(false);
      },
    });
    this.api.getAiOpsTasks(30).subscribe({
      next: (res) => this.tasks.set(res.tasks ?? []),
      error: () => this.tasks.set([]),
    });
  }

  toggleKillSwitch(enabled: boolean): void {
    this.toggling.set(true);
    this.api.setAiKillSwitch(enabled).subscribe({
      next: () => {
        this.toggling.set(false);
        this.refresh();
      },
      error: (err) => {
        this.error.set(err?.error?.message || 'Failed to update kill switch.');
        this.toggling.set(false);
      },
    });
  }
}
