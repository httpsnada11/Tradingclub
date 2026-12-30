import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { I18nService } from '../../../../shared/i18n/i18n.service';
import { StateMessageComponent } from '../../../../shared/ui/state-message/state-message.component';
import { JournalFacade } from '../../journal.facade';
import { PerformancePeriod, SymbolPerformanceDto } from '../../types/journal.types';

export const MAX_CUSTOM_RANGE_DAYS = 366;

export function validateCustomDateRange(
  fromDate: string,
  toDate: string,
  nowMs: number = Date.now(),
): string | null {
  if (!fromDate || !toDate) {
    return 'Both start and end dates are required.';
  }

  const fromMs = Date.parse(`${fromDate}T00:00:00Z`);
  const toMs = Date.parse(`${toDate}T23:59:59.999Z`);
  if (Number.isNaN(fromMs) || Number.isNaN(toMs)) {
    return 'Please enter valid dates.';
  }

  if (fromMs > toMs) {
    return 'Start date must be on or before end date.';
  }

  if (toMs > nowMs) {
    return 'End date cannot be in the future.';
  }

  const spanDays = (toMs - fromMs) / (1000 * 60 * 60 * 24);
  if (spanDays > MAX_CUSTOM_RANGE_DAYS) {
    return `Custom range cannot exceed ${MAX_CUSTOM_RANGE_DAYS} days.`;
  }

  return null;
}

@Component({
  selector: 'app-performance-summary',
  standalone: true,
  imports: [DecimalPipe, FormsModule, StateMessageComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="perf-shell">
      <div class="perf-header-row">
        <div class="segmented" role="group" [attr.aria-label]="i18n.t('journal.perf.period')">
          @for (period of periods; track period) {
            <button
              type="button"
              class="seg-btn"
              [class.active]="facade.selectedPeriod() === period"
              [attr.aria-pressed]="facade.selectedPeriod() === period"
              (click)="selectPeriod(period)"
            >
              {{ period === 'custom' ? i18n.t('journal.perf.custom') : period.toUpperCase() }}
            </button>
          }
        </div>
        <button type="button" class="refresh-btn" [disabled]="facade.loading()" (click)="refresh()">
          Refresh
        </button>
      </div>

      @if (facade.selectedPeriod() === 'custom') {
        <form class="custom-range" (ngSubmit)="applyCustomRange()" novalidate>
          <label class="date-field">
            <span>{{ i18n.t('journal.perf.from') }}</span>
            <input
              type="date"
              name="fromDate"
              [ngModel]="fromDate()"
              (ngModelChange)="fromDate.set($event)"
              [attr.aria-invalid]="!!rangeError()"
            />
          </label>
          <label class="date-field">
            <span>{{ i18n.t('journal.perf.to') }}</span>
            <input
              type="date"
              name="toDate"
              [ngModel]="toDate()"
              (ngModelChange)="toDate.set($event)"
              [attr.aria-invalid]="!!rangeError()"
            />
          </label>
          <button type="submit" class="apply-btn" [disabled]="facade.loading()">
            {{ i18n.t('journal.perf.apply') }}
          </button>
        </form>
      }

      @if (rangeError(); as msg) {
        <p class="range-error" role="alert">{{ msg }}</p>
      }

      @if (facade.performance(); as summary) {
        <div class="dashboard-grid">
          <div class="main-col">
            @if (summary.byCurrency.length === 0) {
              <app-state-message
                [title]="i18n.t('journal.perf.emptyTitle')"
                [message]="i18n.t('journal.perf.emptyMessage')"
              />
            } @else {
              @for (group of summary.byCurrency; track group.currency) {
                <section class="panel" [attr.aria-label]="group.currency">
                  <div class="panel-head">
                    <h2 class="panel-title">{{ group.currency }}</h2>
                    <span class="pill">{{ group.closedCount }} closed</span>
                  </div>
                  <div class="kpi-grid">
                    <div class="kpi-card">
                      <span class="kpi-label">{{ i18n.t('journal.perf.netPnl') }}</span>
                      <span
                        class="kpi-value tabular"
                        [class.pos]="group.totalNetPnl > 0"
                        [class.neg]="group.totalNetPnl < 0"
                      >
                        {{ group.totalNetPnl | number: '1.2-2' }} {{ group.currency }}
                      </span>
                    </div>
                    <div class="kpi-card">
                      <span class="kpi-label">{{ i18n.t('journal.perf.winRate') }}</span>
                      <span class="kpi-value tabular">
                        {{ group.winRate !== null ? (group.winRate | number: '1.2-2') + '%' : '—' }}
                      </span>
                    </div>
                    <div class="kpi-card">
                      <span class="kpi-label">{{ i18n.t('journal.perf.profitFactor') }}</span>
                      <span class="kpi-value tabular">
                        {{ group.profitFactor !== null ? (group.profitFactor | number: '1.2-2') : '—' }}
                      </span>
                    </div>
                    <div class="kpi-card">
                      <span class="kpi-label">{{ i18n.t('journal.perf.record') }}</span>
                      <span class="kpi-value tabular">
                        {{ group.winningTrades }}W / {{ group.losingTrades }}L / {{ group.breakevenTrades }}BE
                      </span>
                    </div>
                    <div class="kpi-card">
                      <span class="kpi-label">{{ i18n.t('journal.perf.avgWin') }}</span>
                      <span class="kpi-value tabular pos">
                        {{ group.averageWin !== null ? (group.averageWin | number: '1.2-2') : '—' }}
                      </span>
                    </div>
                    <div class="kpi-card">
                      <span class="kpi-label">{{ i18n.t('journal.perf.avgLoss') }}</span>
                      <span class="kpi-value tabular neg">
                        {{ group.averageLoss !== null ? (group.averageLoss | number: '1.2-2') : '—' }}
                      </span>
                    </div>
                  </div>
                </section>
              }
            }

            @if (facade.symbolPerformance().length > 0) {
              <section class="panel">
                <div class="panel-head">
                  <h2 class="panel-title">{{ i18n.t('journal.perf.bySymbol') }}</h2>
                </div>
                <div class="table-wrap">
                  <table class="symbols-table">
                    <thead>
                      <tr>
                        <th>{{ i18n.t('journal.perf.col.symbol') }}</th>
                        <th>{{ i18n.t('journal.perf.col.currency') }}</th>
                        <th class="num">{{ i18n.t('journal.perf.col.closed') }}</th>
                        <th class="num">{{ i18n.t('journal.perf.col.winRate') }}</th>
                        <th class="num">{{ i18n.t('journal.perf.col.netPnl') }}</th>
                        <th class="num">{{ i18n.t('journal.perf.col.profitFactor') }}</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (row of facade.symbolPerformance(); track row.symbol + '-' + row.currency) {
                        <tr>
                          <td><strong>{{ row.symbol }}</strong></td>
                          <td>{{ row.currency }}</td>
                          <td class="num tabular">{{ row.closedCount }}</td>
                          <td class="num tabular">{{ row.winRate !== null ? (row.winRate | number: '1.2-2') + '%' : '—' }}</td>
                          <td class="num tabular" [class.pos]="row.totalNetPnl > 0" [class.neg]="row.totalNetPnl < 0">
                            <strong>{{ row.totalNetPnl | number: '1.2-2' }}</strong>
                          </td>
                          <td class="num tabular">{{ row.profitFactor !== null ? (row.profitFactor | number: '1.2-2') : '—' }}</td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              </section>
            }
          </div>

          <aside class="side-col">
            <section class="panel">
              <div class="panel-head">
                <h2 class="panel-title">Summary</h2>
                <span class="pill">Manual</span>
              </div>
              <dl class="summary-list">
                <div class="summary-row">
                  <dt>{{ i18n.t('journal.perf.openTrades') }}</dt>
                  <dd class="tabular">{{ summary.openTrades }}</dd>
                </div>
                <div class="summary-row">
                  <dt>{{ i18n.t('journal.perf.closedCount') }}</dt>
                  <dd class="tabular">{{ summary.closedCount }}</dd>
                </div>
                <div class="summary-row">
                  <dt>{{ i18n.t('journal.perf.unscoredTrades') }}</dt>
                  <dd class="tabular">{{ summary.unscoredTrades }}</dd>
                </div>
              </dl>
            </section>

            @if (bestSymbol() || worstSymbol()) {
              <section class="panel">
                <div class="panel-head">
                  <h2 class="panel-title">Insights</h2>
                </div>
                <div class="insights-grid">
                  @if (bestSymbol(); as best) {
                    <div class="insight-card best">
                      <span class="insight-label">Best symbol</span>
                      <strong class="insight-symbol">{{ best.symbol }}</strong>
                      <span class="insight-val tabular">{{ best.totalNetPnl | number: '1.2-2' }} {{ best.currency }}</span>
                      <span class="insight-meta">{{ best.closedCount }} trades</span>
                    </div>
                  }
                  @if (worstSymbol(); as worst) {
                    <div class="insight-card worst">
                      <span class="insight-label">Worst symbol</span>
                      <strong class="insight-symbol">{{ worst.symbol }}</strong>
                      <span class="insight-val tabular">{{ worst.totalNetPnl | number: '1.2-2' }} {{ worst.currency }}</span>
                      <span class="insight-meta">{{ worst.closedCount }} trades</span>
                    </div>
                  }
                </div>
              </section>
            }

            <section class="panel">
              <div class="panel-head">
                <h2 class="panel-title">Winning vs Losing</h2>
              </div>
              <div class="wl-bar" aria-hidden="true">
                <div class="wl-win" [style.width.%]="winSharePct()"></div>
                <div class="wl-loss" [style.width.%]="100 - winSharePct()"></div>
              </div>
              <div class="wl-stats">
                <div class="wl-box">
                  <span class="kpi-label">Winning</span>
                  <strong class="tabular pos">{{ totalWins() }}</strong>
                </div>
                <div class="wl-box">
                  <span class="kpi-label">Losing</span>
                  <strong class="tabular neg">{{ totalLosses() }}</strong>
                </div>
              </div>
            </section>
          </aside>
        </div>
      }
    </section>
  `,
  styles: `
    .perf-shell { display: flex; flex-direction: column; gap: 1rem; }
    .perf-header-row { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 0.75rem; }
    .segmented { display: inline-grid; grid-template-columns: repeat(4, minmax(64px, 1fr)); gap: 0.25rem; padding: 0.25rem; border-radius: 10px; border: 1px solid var(--border-subtle, rgba(128,128,128,0.28)); background: var(--bg-surface, rgba(128,128,128,0.06)); }
    .seg-btn { border: none; background: transparent; color: var(--text-secondary, inherit); padding: 0.45rem 0.75rem; border-radius: 7px; font: inherit; font-size: 0.8125rem; font-weight: 600; cursor: pointer; }
    .seg-btn.active { background: var(--accent, #2563eb); color: #fff; }
    .refresh-btn, .apply-btn { border: 1px solid var(--border-subtle, rgba(128,128,128,0.35)); background: var(--bg-surface, transparent); color: var(--text-primary, inherit); padding: 0.45rem 0.9rem; border-radius: 8px; font: inherit; font-size: 0.8125rem; font-weight: 600; cursor: pointer; }
    .apply-btn { background: var(--accent, #2563eb); color: #fff; border-color: var(--accent, #2563eb); }
    .custom-range { display: flex; flex-wrap: wrap; align-items: flex-end; gap: 0.75rem; }
    .date-field { display: flex; flex-direction: column; gap: 0.25rem; font-size: 0.8125rem; color: var(--text-secondary, inherit); }
    .date-field input { padding: 0.4rem 0.6rem; border: 1px solid var(--border-subtle, rgba(128,128,128,0.35)); border-radius: 8px; background: var(--bg-surface, transparent); color: var(--text-primary, inherit); font: inherit; }
    .range-error { margin: 0; color: var(--danger, #dc2626); font-size: 0.875rem; }
    .dashboard-grid { display: grid; grid-template-columns: minmax(0, 1fr) 320px; gap: 1rem; align-items: start; }
    .main-col, .side-col { display: flex; flex-direction: column; gap: 1rem; min-width: 0; }
    .panel { padding: 1.125rem; border: 1px solid var(--border-subtle, rgba(128,128,128,0.25)); border-radius: 12px; background: var(--bg-surface, transparent); display: flex; flex-direction: column; gap: 0.875rem; }
    .panel-head { display: flex; align-items: center; justify-content: space-between; gap: 0.5rem; }
    .panel-title { margin: 0; font-size: 1rem; font-weight: 600; }
    .pill { font-size: 0.7rem; font-weight: 600; text-transform: uppercase; letter-spacing: 0.03em; padding: 0.15rem 0.55rem; border-radius: 999px; border: 1px solid var(--border-subtle, rgba(128,128,128,0.3)); color: var(--text-secondary, inherit); }
    .kpi-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(150px, 1fr)); gap: 0.65rem; }
    .kpi-card { display: flex; flex-direction: column; gap: 0.3rem; padding: 0.75rem 0.875rem; border: 1px solid var(--border-subtle, rgba(128,128,128,0.22)); border-radius: 10px; }
    .kpi-label { font-size: 0.7rem; font-weight: 600; text-transform: uppercase; letter-spacing: 0.04em; color: var(--text-secondary, inherit); }
    .kpi-value { font-size: 1.0625rem; font-weight: 700; }
    .tabular { font-variant-numeric: tabular-nums; }
    .pos { color: var(--success, #16a34a); }
    .neg { color: var(--danger, #dc2626); }
    .table-wrap { overflow-x: auto; }
    .symbols-table { width: 100%; border-collapse: collapse; min-width: 480px; font-size: 0.875rem; }
    .symbols-table th, .symbols-table td { padding: 0.6rem 0.7rem; text-align: left; border-bottom: 1px solid var(--border-subtle, rgba(128,128,128,0.18)); }
    .symbols-table th { font-size: 0.7rem; font-weight: 600; text-transform: uppercase; letter-spacing: 0.04em; color: var(--text-secondary, inherit); }
    .symbols-table .num { text-align: right; }
    .symbols-table tbody tr:last-child td { border-bottom: none; }
    .summary-list { margin: 0; display: flex; flex-direction: column; gap: 0.6rem; }
    .summary-row { display: flex; justify-content: space-between; font-size: 0.875rem; }
    .summary-row dt { color: var(--text-secondary, inherit); }
    .summary-row dd { margin: 0; font-weight: 600; }
    .insights-grid { display: grid; grid-template-columns: 1fr 1fr; gap: 0.6rem; }
    .insight-card { display: flex; flex-direction: column; gap: 0.2rem; padding: 0.75rem; border-radius: 10px; border: 1px solid transparent; }
    .insight-card.best { background: rgba(22, 163, 74, 0.1); border-color: rgba(22, 163, 74, 0.28); }
    .insight-card.worst { background: rgba(220, 38, 38, 0.1); border-color: rgba(220, 38, 38, 0.28); }
    .insight-label { font-size: 0.65rem; font-weight: 700; text-transform: uppercase; letter-spacing: 0.04em; color: var(--text-secondary, inherit); }
    .insight-symbol { font-size: 0.95rem; }
    .insight-val { font-size: 0.8125rem; font-weight: 600; }
    .insight-meta { font-size: 0.7rem; color: var(--text-secondary, inherit); }
    .wl-bar { display: flex; height: 8px; border-radius: 999px; overflow: hidden; background: rgba(128,128,128,0.2); }
    .wl-win { background: var(--success, #16a34a); }
    .wl-loss { background: var(--danger, #dc2626); }
    .wl-stats { display: grid; grid-template-columns: 1fr 1fr; gap: 0.6rem; }
    .wl-box { display: flex; flex-direction: column; gap: 0.2rem; padding: 0.6rem 0.75rem; border-radius: 8px; border: 1px solid var(--border-subtle, rgba(128,128,128,0.22)); }
    @media (max-width: 1024px) {
      .dashboard-grid { grid-template-columns: 1fr; }
    }
  `,
})
export class PerformanceSummaryComponent {
  readonly facade = inject(JournalFacade);
  readonly i18n = inject(I18nService);

  readonly periods: PerformancePeriod[] = ['30d', '60d', '90d', 'custom'];
  readonly fromDate = signal('');
  readonly toDate = signal('');
  readonly rangeError = signal<string | null>(null);

  readonly bestSymbol = computed<SymbolPerformanceDto | null>(() => {
    const rows = this.facade.symbolPerformance();
    if (rows.length === 0) return null;
    return rows.reduce((best, r) => (r.totalNetPnl > best.totalNetPnl ? r : best), rows[0]);
  });

  readonly worstSymbol = computed<SymbolPerformanceDto | null>(() => {
    const rows = this.facade.symbolPerformance();
    if (rows.length === 0) return null;
    return rows.reduce((worst, r) => (r.totalNetPnl < worst.totalNetPnl ? r : worst), rows[0]);
  });

  readonly totalWins = computed(() =>
    (this.facade.performance()?.byCurrency ?? []).reduce((sum, c) => sum + c.winningTrades, 0),
  );

  readonly totalLosses = computed(() =>
    (this.facade.performance()?.byCurrency ?? []).reduce((sum, c) => sum + c.losingTrades, 0),
  );

  readonly winSharePct = computed(() => {
    const total = this.totalWins() + this.totalLosses();
    return total > 0 ? Math.round((this.totalWins() / total) * 100) : 50;
  });

  selectPeriod(period: PerformancePeriod): void {
    this.rangeError.set(null);
    if (period === 'custom') {
      this.facade.selectedPeriod.set('custom');
      return;
    }
    void this.facade.loadOverview(period);
  }

  refresh(): void {
    if (this.facade.selectedPeriod() === 'custom' && this.fromDate() && this.toDate()) {
      this.applyCustomRange();
      return;
    }
    void this.facade.loadOverview(this.facade.selectedPeriod());
  }

  applyCustomRange(): void {
    const error = validateCustomDateRange(this.fromDate(), this.toDate());
    if (error) {
      this.rangeError.set(error);
      return;
    }

    this.rangeError.set(null);
    const fromUtc = `${this.fromDate()}T00:00:00Z`;
    const toUtc = `${this.toDate()}T23:59:59Z`;
    void this.facade.loadOverview('custom', fromUtc, toUtc);
  }
}
