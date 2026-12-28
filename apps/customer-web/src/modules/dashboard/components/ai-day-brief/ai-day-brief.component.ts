import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AiAgentApiClient,
  AiTaskResponse,
  MarketBriefingPayload,
} from '../../../../shared/ai/ai-agent.client';
import { AiDrawerStateService } from '../../../../shared/ai/ai-drawer-state.service';
import { IconComponent } from '../../../../shared/ui/icon/icon.component';

type BriefMode = 'day' | 'week' | 'month';
type SentimentTone = 'bullish' | 'bearish' | 'neutral';

function isoDate(offsetDays = 0): string {
  const d = new Date();
  d.setUTCDate(d.getUTCDate() + offsetDays);
  return d.toISOString().slice(0, 10);
}

function addDays(baseIso: string, days: number): string {
  const d = new Date(`${baseIso}T00:00:00Z`);
  if (Number.isNaN(d.getTime())) return baseIso;
  d.setUTCDate(d.getUTCDate() + days);
  return d.toISOString().slice(0, 10);
}

function monthBounds(monthIso: string): { from: string; to: string } {
  const [yStr, mStr] = monthIso.split('-');
  const y = Number(yStr);
  const m = Number(mStr);
  if (!y || !m) {
    const today = isoDate(0);
    return { from: today, to: today };
  }
  const start = new Date(Date.UTC(y, m - 1, 1));
  const end = new Date(Date.UTC(y, m, 0));
  return {
    from: start.toISOString().slice(0, 10),
    to: end.toISOString().slice(0, 10),
  };
}

@Component({
  selector: 'app-ai-day-brief',
  standalone: true,
  imports: [FormsModule, IconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="ai-brief" aria-label="AI Calendar Outlook">
      <header class="brief-header">
        <div class="brief-heading">
          <span class="brief-icon"><app-icon name="sparkles" [size]="18" /></span>
          <div>
            <h2>AI Market Outlook</h2>
            <p class="brief-sub">
              Clear summary of scheduled economic releases and latest market news
            </p>
          </div>
        </div>

        <div class="mode-tabs" role="group" aria-label="Analysis period">
          <button type="button" class="day-chip" [class.active]="mode() === 'day'" (click)="setMode('day')">Day</button>
          <button type="button" class="day-chip" [class.active]="mode() === 'week'" (click)="setMode('week')">Week</button>
          <button type="button" class="day-chip" [class.active]="mode() === 'month'" (click)="setMode('month')">Month</button>
        </div>
      </header>

      <div class="brief-controls">
        @if (mode() === 'month') {
          <input
            type="month"
            class="brief-input"
            aria-label="Select month"
            [ngModel]="selectedMonth()"
            (ngModelChange)="selectedMonth.set($event)"
          />
        } @else {
          <button type="button" class="day-chip" [class.active]="selectedDate() === todayIso" (click)="selectedDate.set(todayIso)">Today</button>
          <button type="button" class="day-chip" [class.active]="selectedDate() === tomorrowIso" (click)="selectedDate.set(tomorrowIso)">Tomorrow</button>
          <input
            type="date"
            class="brief-input"
            aria-label="Select date"
            [ngModel]="selectedDate()"
            (ngModelChange)="selectedDate.set($event)"
          />
        }

        <select class="brief-input" aria-label="Select symbol" [ngModel]="symbol()" (ngModelChange)="symbol.set($event)">
          @for (sym of symbols; track sym) {
            <option [value]="sym">{{ sym }}</option>
          }
        </select>

        @if (currencyFilter() !== 'all') {
          <span class="meta-pill">{{ currencyFilter() }}</span>
        }
        @if (impactFilter() !== 'all') {
          <span class="meta-pill">{{ impactFilter() }} impact</span>
        }

        <button type="button" class="run-btn" [disabled]="loading()" (click)="runBrief()">
          @if (loading()) {
            <span>Analyzing...</span>
          } @else {
            <span>Analyze {{ mode() === 'month' ? 'Month' : mode() === 'week' ? 'Week' : 'Day' }}</span>
          }
        </button>
      </div>

      <form class="ask-row" (ngSubmit)="runBrief()">
        <input
          type="text"
          class="ask-input"
          name="question"
          placeholder="Ask about a specific event, release, or currency impact (optional)..."
          [ngModel]="question()"
          (ngModelChange)="question.set($event)"
          [disabled]="loading()"
        />
      </form>

      @if (error()) {
        <div class="brief-error" role="alert">
          <app-icon name="alert" [size]="16" />
          <span>{{ error() }}</span>
        </div>
      } @else if (loading()) {
        <p class="brief-empty">
          Reviewing economic releases and news for <strong>{{ windowLabel() }}</strong> ({{ symbol() }})...
        </p>
      } @else if (brief(); as b) {
        <div class="brief-body">
          <div class="brief-meta">
            <span class="meta-pill strong">{{ b.symbol || symbol() }}</span>
            <span class="meta-pill">{{ windowLabel() }}</span>
            @if (result()?.provenance; as prov) {
              <span class="meta-pill subtle">Based on {{ prov.sample_size }} events &amp; headlines</span>
            }
          </div>

          @if (b.regime_summary) {
            <div class="outlook-card">
              <div class="card-label-row">
                <span class="card-label">Outlook</span>
                @if (sentimentTone(); as tone) {
                  @if (tone !== 'neutral') {
                    <span class="tone-badge" [attr.data-tone]="tone">
                      {{ tone === 'bullish' ? 'Bullish Bias' : 'Bearish Bias' }}
                    </span>
                  }
                }
              </div>
              <p class="outlook-text">{{ b.regime_summary }}</p>
            </div>
          } @else if (b.market_fact_packet) {
            <div class="outlook-card">
              <span class="card-label">Summary Unavailable</span>
              <p class="outlook-text">
                We couldn't generate the AI summary right now, though {{ b.market_fact_packet.source_attributions.length }} scheduled events and headlines were found for this period. Please try again shortly.
              </p>
            </div>
          }

          @if ((b.bullish_drivers?.length ?? 0) > 0 || (b.bearish_drivers?.length ?? 0) > 0) {
            <div class="drivers-grid">
              <div class="driver-col bullish">
                <h3>Upside Drivers</h3>
                @if (b.bullish_drivers?.length) {
                  <ul>
                    @for (item of b.bullish_drivers!; track item) {
                      <li>{{ item }}</li>
                    }
                  </ul>
                } @else {
                  <p class="driver-none">No major upside drivers highlighted for this window.</p>
                }
              </div>
              <div class="driver-col bearish">
                <h3>Downside Risks</h3>
                @if (b.bearish_drivers?.length) {
                  <ul>
                    @for (item of b.bearish_drivers!; track item) {
                      <li>{{ item }}</li>
                    }
                  </ul>
                } @else {
                  <p class="driver-none">No major downside drivers highlighted for this window.</p>
                }
              </div>
            </div>
          }

          @if (b.highlights?.length) {
            <div class="highlights-card">
              <span class="card-label">Key Releases &amp; Headlines</span>
              <ul class="highlights-list">
                @for (item of b.highlights!; track item) {
                  <li>{{ item }}</li>
                }
              </ul>
            </div>
          }

          @if (b.macro_risk_note) {
            <div class="risk-card">
              <span class="card-label risk-label">Key Risks to Watch</span>
              <p class="risk-text">{{ b.macro_risk_note }}</p>
            </div>
          }

          <footer class="brief-footer">
            <span class="provenance-note">
              For educational insight only — not financial advice.
            </span>
            <button type="button" class="link-btn" (click)="openFollowUp()">
              Ask follow-up question
              <app-icon name="arrow-right" [size]="14" />
            </button>
          </footer>
        </div>
      } @else {
        <p class="brief-empty">
          Select a day on the calendar, switch between <strong>Day / Week / Month</strong>, or click the sparkle icon on any event below for an instant summary.
        </p>
      }
    </section>
  `,
  styles: [
    `
      :host { display: block; }
      .ai-brief { padding: var(--space-4); border-radius: var(--radius-lg); border: 1px solid var(--border-subtle); background: var(--bg-surface); display: flex; flex-direction: column; gap: var(--space-3); }
      .brief-header { display: flex; align-items: center; justify-content: space-between; gap: var(--space-3); flex-wrap: wrap; }
      .brief-heading { display: flex; align-items: center; gap: var(--space-3); }
      .brief-icon { width: 36px; height: 36px; border-radius: var(--radius-md); display: inline-flex; align-items: center; justify-content: center; background: color-mix(in srgb, var(--accent) 16%, transparent); color: var(--accent); flex-shrink: 0; }
      h2 { margin: 0; font-size: var(--font-md); font-weight: 700; }
      .brief-sub { margin: 2px 0 0; font-size: var(--font-xs); color: var(--text-secondary); }
      .mode-tabs, .brief-controls { display: flex; align-items: center; gap: var(--space-2); flex-wrap: wrap; }
      .day-chip, .brief-input, .run-btn, .ask-input { min-height: 36px; padding: 0 var(--space-3); border-radius: var(--radius-sm); border: 1px solid var(--border-subtle); background: var(--bg-elevated); color: var(--text-primary); font-size: var(--font-xs); }
      .day-chip { cursor: pointer; font-weight: 600; }
      .day-chip.active { border-color: var(--accent); color: var(--accent); background: color-mix(in srgb, var(--accent) 12%, var(--bg-elevated)); }
      .run-btn { cursor: pointer; background: var(--accent); border-color: var(--accent); color: var(--bg-primary); font-weight: 700; padding-inline: var(--space-4); }
      .run-btn:disabled { opacity: 0.6; cursor: wait; }
      .ask-row { display: flex; }
      .ask-input { flex: 1; }
      .brief-error { display: flex; align-items: center; gap: var(--space-2); padding: var(--space-3); border-radius: var(--radius-sm); border: 1px solid color-mix(in srgb, var(--danger, #f7768e) 45%, transparent); color: var(--danger, #f7768e); font-size: var(--font-xs); }
      .brief-empty { margin: 0; font-size: var(--font-xs); color: var(--text-secondary); line-height: 1.5; }
      .brief-body { display: flex; flex-direction: column; gap: var(--space-3); }
      .brief-meta { display: flex; flex-wrap: wrap; align-items: center; gap: var(--space-2); }
      .meta-pill { padding: 3px 10px; border-radius: var(--radius-pill); border: 1px solid var(--border-subtle); background: var(--bg-elevated); font-size: 11px; font-weight: 600; }
      .meta-pill.strong { color: var(--text-primary); border-color: color-mix(in srgb, var(--accent) 40%, var(--border-subtle)); }
      .meta-pill.subtle { color: var(--text-secondary); font-weight: 500; }
      .outlook-card { padding: var(--space-3) var(--space-4); border-radius: var(--radius-md); background: var(--bg-elevated); border: 1px solid var(--border-subtle); display: flex; flex-direction: column; gap: 6px; }
      .card-label-row { display: flex; align-items: center; justify-content: space-between; gap: var(--space-2); flex-wrap: wrap; }
      .card-label { font-size: 11px; font-weight: 700; text-transform: uppercase; letter-spacing: 0.05em; color: var(--text-secondary); }
      .tone-badge { padding: 2px 10px; border-radius: var(--radius-pill); font-size: 11px; font-weight: 700; }
      .tone-badge[data-tone='bullish'] { color: var(--success, #22c55e); background: color-mix(in srgb, var(--success, #22c55e) 14%, transparent); }
      .tone-badge[data-tone='bearish'] { color: var(--danger, #f7768e); background: color-mix(in srgb, var(--danger, #f7768e) 14%, transparent); }
      .outlook-text { margin: 0; font-size: var(--font-sm); font-weight: 500; line-height: 1.6; color: var(--text-primary); }
      .drivers-grid { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: var(--space-3); }
      .driver-col { padding: var(--space-3) var(--space-4); border-radius: var(--radius-md); background: var(--bg-elevated); border: 1px solid var(--border-subtle); }
      .driver-col.bullish h3 { color: var(--success, #22c55e); }
      .driver-col.bearish h3 { color: var(--danger, #f7768e); }
      .driver-col h3 { margin: 0 0 var(--space-2); font-size: 11px; font-weight: 700; text-transform: uppercase; letter-spacing: 0.05em; }
      .driver-col ul { margin: 0; padding-inline-start: 18px; font-size: var(--font-xs); line-height: 1.6; }
      .driver-none { margin: 0; font-size: var(--font-xs); color: var(--text-secondary); }
      .risk-card { padding: var(--space-3) var(--space-4); border-radius: var(--radius-md); background: color-mix(in srgb, var(--warning) 9%, var(--bg-elevated)); border: 1px solid color-mix(in srgb, var(--warning) 30%, var(--border-subtle)); display: flex; flex-direction: column; gap: 6px; }
      .highlights-card { padding: var(--space-3) var(--space-4); border-radius: var(--radius-md); background: var(--bg-elevated); border: 1px solid var(--border-subtle); display: flex; flex-direction: column; gap: 6px; }
      .highlights-list { margin: 0; padding-inline-start: 18px; font-size: var(--font-xs); line-height: 1.65; color: var(--text-primary); }
      .risk-label { color: var(--warning); }
      .risk-text { margin: 0; font-size: var(--font-sm); line-height: 1.6; color: var(--text-primary); }
      .brief-footer { display: flex; align-items: center; justify-content: space-between; gap: var(--space-3); flex-wrap: wrap; padding-top: var(--space-2); border-top: 1px solid var(--border-subtle); }
      .provenance-note { font-size: 11px; color: var(--text-secondary); }
      .link-btn { display: inline-flex; align-items: center; gap: var(--space-1); border: 0; background: transparent; color: var(--accent); font-size: var(--font-xs); font-weight: 700; cursor: pointer; padding: var(--space-1) 0; }
      @media (max-width: 768px) { .drivers-grid { grid-template-columns: 1fr; } }
    `,
  ],
})
export class AiDayBriefComponent {
  private readonly aiClient = inject(AiAgentApiClient);
  private readonly drawer = inject(AiDrawerStateService);

  readonly externalDate = input<string | null>(null);
  readonly currencyFilter = input<string>('all');
  readonly impactFilter = input<string>('all');

  protected readonly todayIso = isoDate(0);
  protected readonly tomorrowIso = isoDate(1);
  protected readonly symbols = ['XAUUSD', 'EURUSD', 'GBPUSD', 'USDJPY', 'BTCUSD'];

  protected readonly mode = signal<BriefMode>('day');
  protected readonly selectedDate = signal<string>(this.todayIso);
  protected readonly selectedMonth = signal<string>(this.todayIso.slice(0, 7));
  protected readonly symbol = signal<string>('XAUUSD');
  protected readonly question = signal<string>('');
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly result = signal<AiTaskResponse | null>(null);

  protected readonly windowRange = computed<{ from: string; to: string; label: string }>(() => {
    if (this.mode() === 'month') {
      const b = monthBounds(this.selectedMonth());
      return { from: b.from, to: b.to, label: this.selectedMonth() };
    }
    if (this.mode() === 'week') {
      const from = this.selectedDate();
      const to = addDays(from, 6);
      return { from, to, label: `${from} to ${to}` };
    }
    const day = this.selectedDate();
    return { from: day, to: day, label: day };
  });

  protected readonly windowLabel = computed(() => this.windowRange().label);

  protected readonly brief = computed<MarketBriefingPayload | null>(() => {
    const out = this.result()?.output_payload;
    return out ? (out as MarketBriefingPayload) : null;
  });

  protected readonly sentimentTone = computed<SentimentTone>(() => {
    const text = (this.brief()?.regime_summary ?? '').toLowerCase();
    if (text.includes('bullish')) return 'bullish';
    if (text.includes('bearish')) return 'bearish';
    return 'neutral';
  });

  constructor() {
    effect(() => {
      const ext = this.externalDate();
      if (ext) {
        this.selectedDate.set(ext);
        this.selectedMonth.set(ext.slice(0, 7));
      }
    });
  }

  protected setMode(m: BriefMode): void {
    this.mode.set(m);
  }

  analyzeEvent(dateIso: string, currency: string, title: string): void {
    this.mode.set('day');
    this.selectedDate.set(dateIso);
    this.question.set(`Analyze the ${currency} event "${title}" on ${dateIso} and its potential market impact.`);
    const mappedSymbol =
      currency === 'EUR' ? 'EURUSD' :
      currency === 'GBP' ? 'GBPUSD' :
      currency === 'JPY' ? 'USDJPY' :
      'XAUUSD';
    this.symbol.set(mappedSymbol);
    this.runBrief();
  }

  protected runBrief(): void {
    const range = this.windowRange();
    this.loading.set(true);
    this.error.set(null);
    this.aiClient
      .runMarketContext({
        symbol: this.symbol(),
        targetDate: this.mode() === 'day' ? range.from : undefined,
        dateFrom: this.mode() === 'day' ? undefined : range.from,
        dateTo: this.mode() === 'day' ? undefined : range.to,
        currencies: this.currencyFilter(),
        impact: this.impactFilter(),
        userQuery: this.question().trim() || undefined,
      })
      .subscribe({
        next: (res) => {
          this.result.set(res);
          this.loading.set(false);
        },
        error: (err) => {
          const msg =
            err?.error?.error_code === 'AI_KILL_SWITCH_ACTIVE'
              ? 'AI analysis is temporarily paused by the administrator.'
              : 'Unable to generate analysis right now. Please try again in a moment.';
          this.error.set(msg);
          this.loading.set(false);
        },
      });
  }

  protected openFollowUp(): void {
    const range = this.windowRange();
    this.drawer.openWith({
      symbol: this.symbol(),
      targetDate: range.from,
      currencies: this.currencyFilter(),
      question:
        this.question().trim() ||
        `What should I watch for ${this.symbol()} (${range.label})?`,
      autoRun: false,
    });
  }
}
