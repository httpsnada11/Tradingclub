import { CommonModule } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { JournalCoachCard, Mt5ApiClient } from '../../../shared/mt5/mt5-api.client';
import { Mt5StateService } from '../../../shared/mt5/mt5-state.service';
import { IconComponent } from '../../../shared/ui/icon/icon.component';

@Component({
  selector: 'app-journal-page',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink, IconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="journal-page">
      <header class="page-head">
        <div>
          <h1>Trading Journal</h1>
          <p class="subtitle">
            Closed round-trip trades synced directly from your active MT5 account, paired with AI coaching.
          </p>
        </div>
        <div class="head-actions">
          @if (state.activeAccount()) {
            <select class="input" [ngModel]="periodDays()" (ngModelChange)="periodDays.set(+$event)">
              <option [ngValue]="30">Last 30 days</option>
              <option [ngValue]="90">Last 90 days</option>
              <option [ngValue]="180">Last 180 days</option>
              <option [ngValue]="365">Last 365 days</option>
            </select>
            <button type="button" class="btn primary" [disabled]="analyzing()" (click)="runCoach()">
              <app-icon name="sparkles" [size]="15" />
              <span>{{ analyzing() ? 'Analyzing...' : 'Analyze with AI Coach' }}</span>
            </button>
          } @else {
            <a routerLink="/connect-mt5" class="btn primary">+ Connect MT5</a>
          }
        </div>
      </header>

      @if (!state.activeAccount()) {
        <section class="card empty-card">
          <h2>Connect an MT5 account to populate your journal</h2>
          <p class="muted">
            Once connected, every closed deal syncs automatically with zero manual entry or mock data.
          </p>
          <a routerLink="/connect-mt5" class="btn primary">Connect MT5 Account</a>
        </section>
      } @else {
        @if (state.activeAccount(); as acc) {
          @if (state.overview(); as ov) {
            <div class="kpi-strip">
              <div class="kpi card">
                <span class="kpi-label">Realized PnL</span>
                <span class="kpi-val" [class.pos]="ov.totalRealizedPnl >= 0" [class.neg]="ov.totalRealizedPnl < 0">
                  {{ ov.totalRealizedPnl | number:'1.2-2' }} {{ acc.currency }}
                </span>
                <span class="kpi-sub">Account #{{ acc.accountLogin ?? 'Pending' }} ({{ acc.accountType }})</span>
              </div>
              <div class="kpi card">
                <span class="kpi-label">Closed Trades</span>
                <span class="kpi-val">{{ ov.closedTradesCount }}</span>
                <span class="kpi-sub">
                  {{ ov.closedTradesCount < 20 ? 'Need 20+ for full sample' : 'Sample sufficient' }}
                </span>
              </div>
              <div class="kpi card">
                <span class="kpi-label">Win Rate</span>
                <span class="kpi-val">{{ ov.winRatePct }}%</span>
                <span class="kpi-sub">Profit Factor: {{ ov.profitFactor ?? '—' }}</span>
              </div>
              <div class="kpi card">
                <span class="kpi-label">Stop-Loss Discipline</span>
                <span class="kpi-val">{{ slUsagePct() }}%</span>
                <span class="kpi-sub">{{ slMissingCount() }} trade(s) without SL</span>
              </div>
            </div>

            @if (ov.tiltWarning && ov.tiltWarning.level !== 'none') {
              <section class="tilt-banner" [attr.data-level]="ov.tiltWarning.level">
                <strong>
                  {{ ov.tiltWarning.level === 'high' ? 'Tilt Alert (High Risk):' : 'Behavioral Caution:' }}
                </strong>
                <span>{{ ov.tiltWarning.reasons.join(' · ') }}</span>
              </section>
            }

            @if (coachWarning() || coachCards().length > 0) {
              <section class="card coach-card">
                <div class="panel-head">
                  <h2>AI Coaching Brief</h2>
                  <span class="muted small">Grounded strictly in your verified account history</span>
                </div>
                @if (coachWarning()) {
                  <p class="warn-inline">{{ coachWarning() }}</p>
                }
                @if (coachCards().length > 0) {
                  <div class="cards-grid">
                    @for (c of coachCards(); track c.headline) {
                      <article class="diag-card">
                        <span class="diag-cat">{{ c.category.replaceAll('_', ' ') }}</span>
                        <h3>{{ c.headline }}</h3>
                        <p>{{ c.evidence_summary }}</p>
                        <span class="diag-metric">{{ c.supporting_metric }}</span>
                      </article>
                    }
                  </div>
                }
              </section>
            }

            <section class="card">
              <div class="panel-head">
                <h2>Closed Round-Trip Trades ({{ filteredTrades().length }})</h2>
                <div class="filters">
                  <input
                    class="input"
                    [ngModel]="symbolFilter()"
                    (ngModelChange)="symbolFilter.set($event)"
                    placeholder="Filter symbol (e.g. XAUUSD)"
                  />
                  <button type="button" class="btn small" (click)="state.refreshOverview()">Refresh</button>
                </div>
              </div>

              @if (filteredTrades().length === 0) {
                <p class="muted">
                  {{ ov.closedTrades.length === 0
                    ? 'No closed trades synced yet for this MT5 account.'
                    : 'No trades match the current symbol filter.' }}
                </p>
              } @else {
                <div class="table-wrap">
                  <table>
                    <thead>
                      <tr>
                        <th>Symbol</th>
                        <th>Dir</th>
                        <th>Lots</th>
                        <th>Entry</th>
                        <th>Exit</th>
                        <th>Net PnL</th>
                        <th>R-Mult</th>
                        <th>SL Used</th>
                        <th>Comment</th>
                        <th>Closed (UTC)</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (t of filteredTrades(); track t.tradeId) {
                        <tr>
                          <td><strong>{{ t.symbol }}</strong></td>
                          <td>{{ t.direction }}</td>
                          <td>{{ t.lotSize }}</td>
                          <td>{{ t.entryPrice }}</td>
                          <td>{{ t.exitPrice }}</td>
                          <td [class.pos]="t.netPnl >= 0" [class.neg]="t.netPnl < 0">
                            {{ t.netPnl | number:'1.2-2' }}
                          </td>
                          <td>{{ t.hadStopLoss ? t.rMultiple : '—' }}</td>
                          <td>{{ t.hadStopLoss ? 'Yes' : 'No' }}</td>
                          <td class="muted">{{ t.comment || '—' }}</td>
                          <td>{{ t.closedAtUtc | date:'short':'UTC' }}</td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
            </section>
          } @else {
            <section class="card"><p class="muted">Loading journal trades...</p></section>
          }
        }
      }
    </div>
  `,
  styles: [
    `
      .journal-page { display: flex; flex-direction: column; gap: var(--space-4); }
      .page-head { display: flex; justify-content: space-between; align-items: flex-start; gap: var(--space-4); flex-wrap: wrap; }
      .head-actions { display: flex; gap: 8px; align-items: center; flex-wrap: wrap; }
      h1 { margin: 0; font-size: var(--font-2xl); }
      h2 { margin: 0; font-size: var(--font-md); }
      .subtitle, .muted { color: var(--text-secondary); font-size: var(--font-xs); margin: 4px 0 0; }
      .small { font-size: 11px; }
      .card { padding: var(--space-4); border-radius: var(--radius-lg); border: 1px solid var(--border-subtle); background: var(--bg-surface); }
      .empty-card { display: flex; flex-direction: column; align-items: flex-start; gap: var(--space-3); }
      .kpi-strip { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: var(--space-3); }
      .kpi { display: flex; flex-direction: column; gap: 4px; }
      .kpi-label { font-size: 10px; font-weight: 700; text-transform: uppercase; letter-spacing: 0.05em; color: var(--text-muted); }
      .kpi-val { font-size: var(--font-lg); font-weight: 700; font-variant-numeric: tabular-nums; }
      .kpi-sub { font-size: 11px; color: var(--text-secondary); }
      .tilt-banner { padding: 10px 14px; border-radius: var(--radius-sm); font-size: var(--font-xs); display: flex; gap: 8px; flex-wrap: wrap; border: 1px solid color-mix(in srgb, var(--warning, #f59e0b) 45%, transparent); background: color-mix(in srgb, var(--warning, #f59e0b) 12%, var(--bg-elevated)); }
      .tilt-banner[data-level='high'] { border-color: color-mix(in srgb, var(--danger, #f7768e) 50%, transparent); background: color-mix(in srgb, var(--danger, #f7768e) 12%, var(--bg-elevated)); }
      .panel-head { display: flex; justify-content: space-between; align-items: center; gap: 8px; margin-bottom: var(--space-3); flex-wrap: wrap; }
      .filters { display: flex; gap: 8px; align-items: center; }
      .input { min-height: 36px; padding: 0 10px; border-radius: var(--radius-sm); border: 1px solid var(--border-subtle); background: var(--bg-elevated); color: var(--text-primary); font-size: var(--font-xs); }
      .btn { display: inline-flex; align-items: center; justify-content: center; gap: 6px; min-height: 36px; padding: 0 14px; border-radius: var(--radius-sm); border: 1px solid var(--border-subtle); background: var(--bg-elevated); color: var(--text-primary); font-size: var(--font-xs); font-weight: 700; cursor: pointer; text-decoration: none; }
      .btn.primary { background: var(--accent); border-color: var(--accent); color: var(--bg-primary); }
      .btn.small { min-height: 32px; padding: 0 10px; }
      .btn:disabled { opacity: 0.5; cursor: not-allowed; }
      .warn-inline { font-size: var(--font-xs); color: var(--warning, #f59e0b); margin: 0 0 10px; }
      .coach-card { display: flex; flex-direction: column; gap: var(--space-3); }
      .cards-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(230px, 1fr)); gap: var(--space-3); }
      .diag-card { padding: var(--space-3); border-radius: var(--radius-md); background: var(--bg-elevated); border: 1px solid var(--border-subtle); display: flex; flex-direction: column; gap: 6px; }
      .diag-card h3 { margin: 0; font-size: var(--font-sm); }
      .diag-card p { margin: 0; font-size: var(--font-xs); color: var(--text-secondary); line-height: 1.5; }
      .diag-cat { font-size: 10px; font-weight: 700; text-transform: uppercase; color: var(--accent); }
      .diag-metric { font-size: 11px; font-weight: 600; }
      .table-wrap { overflow-x: auto; }
      table { width: 100%; border-collapse: collapse; font-size: 12px; }
      th, td { text-align: left; padding: 8px; border-bottom: 1px solid color-mix(in srgb, var(--border-subtle) 65%, transparent); white-space: nowrap; }
      th { font-size: 10px; text-transform: uppercase; letter-spacing: 0.04em; color: var(--text-muted); }
      .pos { color: var(--success, #22c55e); font-weight: 600; }
      .neg { color: var(--danger, #f7768e); font-weight: 600; }
      @media (max-width: 1024px) { .kpi-strip { grid-template-columns: repeat(2, minmax(0, 1fr)); } }
      @media (max-width: 600px) { .kpi-strip { grid-template-columns: 1fr; } }
    `,
  ],
})
export class JournalPageComponent implements OnInit {
  protected readonly state = inject(Mt5StateService);
  private readonly api = inject(Mt5ApiClient);

  protected readonly periodDays = signal(180);
  protected readonly symbolFilter = signal('');
  protected readonly analyzing = signal(false);
  protected readonly coachCards = signal<JournalCoachCard[]>([]);
  protected readonly coachWarning = signal<string | null>(null);

  protected readonly filteredTrades = computed(() => {
    const trades = this.state.overview()?.closedTrades ?? [];
    const q = this.symbolFilter().trim().toUpperCase();
    if (!q) return trades;
    return trades.filter((t) => t.symbol.toUpperCase().includes(q));
  });

  protected readonly slMissingCount = computed(() =>
    (this.state.overview()?.closedTrades ?? []).filter((t) => !t.hadStopLoss).length,
  );

  protected readonly slUsagePct = computed(() => {
    const total = this.state.overview()?.closedTrades.length ?? 0;
    if (total === 0) return 0;
    const withSl = total - this.slMissingCount();
    return Math.round((withSl / total) * 100);
  });

  ngOnInit(): void {
    this.state.refreshAccounts(true);
  }

  protected runCoach(): void {
    const acc = this.state.activeAccount();
    if (!acc) return;
    this.analyzing.set(true);
    this.coachWarning.set(null);
    this.coachCards.set([]);
    this.api.analyzeAccount(acc.id, this.periodDays()).subscribe({
      next: (res) => {
        const out = res.output_payload;
        this.coachCards.set(out?.cards ?? []);
        this.coachWarning.set(
          out?.coverage_warning ||
            (res.status === 'degraded_unavailable' ? 'AI coaching summary temporarily unavailable.' : null),
        );
        this.analyzing.set(false);
      },
      error: () => {
        this.coachWarning.set('Could not run AI coaching right now.');
        this.analyzing.set(false);
      },
    });
  }
}
