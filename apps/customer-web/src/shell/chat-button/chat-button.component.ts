import { ChangeDetectionStrategy, Component, effect, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AiAgentApiClient,
  AiTaskHistoryItem,
  AiTaskResponse,
  MarketBriefingPayload,
} from '../../shared/ai/ai-agent.client';
import { AiDrawerStateService } from '../../shared/ai/ai-drawer-state.service';
import { I18nService } from '../../shared/i18n/i18n.service';
import { IconComponent } from '../../shared/ui/icon/icon.component';

interface ChatMessage {
  id: string;
  role: 'user' | 'assistant';
  text: string;
  meta?: string;
  highlights?: string[];
  bullish?: string[];
  bearish?: string[];
  riskNote?: string | null;
}

@Component({
  selector: 'app-chat-button',
  standalone: true,
  imports: [FormsModule, IconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (drawer.open()) {
      <section class="chat-drawer" role="dialog" aria-label="AI Market Assistant">
        <header class="drawer-header">
          <div>
            <p class="chat-title">AI Market Assistant</p>
            <p class="chat-sub">Ask naturally about any day, week, pair, or news</p>
          </div>
          <button type="button" class="icon-btn" aria-label="Close AI Assistant" (click)="drawer.close()">
            <app-icon name="close" [size]="18" />
          </button>
        </header>

        <div class="chips">
          @for (chip of quickPrompts; track chip) {
            <button type="button" class="chip" (click)="askQuick(chip)">{{ chip }}</button>
          }
        </div>

        <div class="messages" aria-live="polite">
          @if (messages().length === 0 && !loading()) {
            <p class="empty-msg">
              Just ask a question — I'll check the right dates, economic releases, and latest headlines automatically.
            </p>
            @if (history().length > 0) {
              <div class="history-list">
                <p class="history-heading">Recent Questions</p>
                @for (item of history(); track item.taskId) {
                  <div class="history-item">
                    <span>Market Outlook</span>
                    <span class="history-meta">
                      {{ item.status === 'completed' ? 'Completed' : 'Unavailable' }}
                    </span>
                  </div>
                }
              </div>
            }
          }

          @for (msg of messages(); track msg.id) {
            <article class="msg" [class.user]="msg.role === 'user'">
              <p class="msg-text">{{ msg.text }}</p>
              @if (msg.highlights?.length) {
                <p class="msg-list-title">Key Releases &amp; Headlines:</p>
                <ul>
                  @for (h of msg.highlights!; track h) {
                    <li>{{ h }}</li>
                  }
                </ul>
              }
              @if (msg.bullish?.length) {
                <p class="msg-list-title">Bullish:</p>
                <ul>
                  @for (b of msg.bullish!; track b) {
                    <li>{{ b }}</li>
                  }
                </ul>
              }
              @if (msg.bearish?.length) {
                <p class="msg-list-title">Bearish / Risk:</p>
                <ul>
                  @for (b of msg.bearish!; track b) {
                    <li>{{ b }}</li>
                  }
                </ul>
              }
              @if (msg.riskNote) {
                <p class="msg-risk">{{ msg.riskNote }}</p>
              }
              @if (msg.meta) {
                <p class="msg-meta">{{ msg.meta }}</p>
              }
            </article>
          }

          @if (loading()) {
            <p class="empty-msg">Checking real economic data and news...</p>
          }
        </div>

        <form class="composer" (ngSubmit)="send()">
          <input
            type="text"
            class="composer-input"
            name="question"
            placeholder="Ask about today, this week, any date, or news..."
            [ngModel]="question()"
            (ngModelChange)="question.set($event)"
            [disabled]="loading()"
          />
          <button type="submit" class="send-btn" [disabled]="loading() || !question().trim()">
            <app-icon name="send" [size]="16" />
          </button>
        </form>
      </section>
    }

    <button
      type="button"
      class="chat-button touch-target"
      [class.open]="drawer.open()"
      [attr.aria-expanded]="drawer.open()"
      [attr.aria-label]="i18n.t(drawer.open() ? 'shell.chat.close' : 'shell.chat.open')"
      (click)="drawer.toggle()"
    >
      <app-icon [name]="drawer.open() ? 'close' : 'chat'" [size]="22" />
    </button>
  `,
  styles: [
    `
      :host {
        position: fixed;
        inset-inline-end: var(--space-6);
        bottom: calc(var(--space-6) + var(--safe-bottom));
        z-index: 45;
        display: flex;
        flex-direction: column;
        align-items: flex-end;
        gap: var(--space-3);
      }

      .chat-button {
        display: inline-flex;
        align-items: center;
        justify-content: center;
        width: 54px;
        height: 54px;
        border-radius: var(--radius-pill);
        border: 1px solid color-mix(in srgb, var(--accent) 55%, transparent);
        background: var(--accent);
        color: var(--bg-primary);
        cursor: pointer;
        box-shadow: var(--shadow-md);
        transition: transform 140ms ease, background 140ms ease;
      }

      .chat-button:hover {
        transform: translateY(-2px);
        background: var(--accent-hover);
      }

      .chat-button.open {
        background: var(--bg-elevated);
        color: var(--text-primary);
      }

      .chat-drawer {
        width: min(390px, calc(100vw - var(--space-6)));
        max-height: min(560px, calc(100dvh - 110px));
        display: flex;
        flex-direction: column;
        gap: var(--space-3);
        padding: var(--space-4);
        border-radius: var(--radius-lg);
        border: 1px solid var(--border-subtle);
        background: var(--bg-surface);
        box-shadow: var(--shadow-md);
      }

      .drawer-header {
        display: flex;
        justify-content: space-between;
        align-items: center;
      }

      .chat-title {
        margin: 0;
        font-size: var(--font-sm);
        font-weight: 700;
      }

      .chat-sub {
        margin: 2px 0 0;
        font-size: 11px;
        color: var(--text-secondary);
      }

      .icon-btn {
        border: 0;
        background: transparent;
        color: var(--text-secondary);
        cursor: pointer;
        padding: 4px;
      }

      .composer-input {
        min-height: 36px;
        padding: 0 var(--space-2);
        border-radius: var(--radius-sm);
        border: 1px solid var(--border-subtle);
        background: var(--bg-elevated);
        color: var(--text-primary);
        font-size: var(--font-xs);
        flex: 1;
      }

      .chips {
        display: flex;
        flex-wrap: wrap;
        gap: 6px;
      }

      .chip {
        border: 1px solid var(--border-subtle);
        background: var(--bg-elevated);
        color: var(--text-secondary);
        border-radius: var(--radius-pill);
        padding: 4px 10px;
        font-size: 11px;
        cursor: pointer;
      }

      .chip:hover {
        border-color: var(--accent);
        color: var(--accent);
      }

      .messages {
        flex: 1;
        overflow-y: auto;
        display: flex;
        flex-direction: column;
        gap: var(--space-2);
        min-height: 180px;
        padding-inline-end: 4px;
      }

      .empty-msg {
        margin: 0;
        font-size: var(--font-xs);
        color: var(--text-secondary);
        line-height: 1.5;
      }

      .history-list {
        margin-top: var(--space-2);
        display: flex;
        flex-direction: column;
        gap: 6px;
      }

      .history-heading {
        margin: 0;
        font-size: 11px;
        font-weight: 700;
        color: var(--text-secondary);
        text-transform: uppercase;
      }

      .history-item {
        display: flex;
        justify-content: space-between;
        padding: 6px 8px;
        border-radius: var(--radius-sm);
        background: var(--bg-elevated);
        font-size: 11px;
      }

      .history-meta {
        color: var(--text-secondary);
      }

      .msg {
        padding: var(--space-3);
        border-radius: var(--radius-md);
        background: var(--bg-elevated);
        border: 1px solid var(--border-subtle);
        font-size: var(--font-xs);
        line-height: 1.5;
      }

      .msg.user {
        align-self: flex-end;
        background: color-mix(in srgb, var(--accent) 18%, var(--bg-elevated));
        border-color: color-mix(in srgb, var(--accent) 45%, transparent);
      }

      .msg-text,
      .msg-risk,
      .msg-list-title,
      .msg-meta {
        margin: 0;
      }

      .msg-list-title {
        margin-top: 6px;
        font-weight: 700;
        color: var(--text-secondary);
      }

      .msg ul {
        margin: 2px 0 0;
        padding-inline-start: 16px;
      }

      .msg-risk {
        margin-top: 6px;
        color: var(--warning);
      }

      .msg-meta {
        margin-top: 6px;
        font-size: 10px;
        color: var(--text-secondary);
      }

      .composer {
        display: flex;
        gap: var(--space-2);
      }

      .send-btn {
        width: 36px;
        height: 36px;
        border-radius: var(--radius-sm);
        border: 0;
        background: var(--accent);
        color: var(--bg-primary);
        cursor: pointer;
        display: inline-flex;
        align-items: center;
        justify-content: center;
      }

      .send-btn:disabled {
        opacity: 0.5;
        cursor: not-allowed;
      }

      @media (max-width: 768px) {
        :host {
          inset-inline-end: max(var(--space-4), var(--safe-right));
          bottom: calc(var(--space-4) + var(--safe-bottom));
        }
      }
    `,
  ],
})
export class ChatButtonComponent {
  protected readonly i18n = inject(I18nService);
  protected readonly drawer = inject(AiDrawerStateService);
  private readonly aiClient = inject(AiAgentApiClient);

  protected readonly quickPrompts = [
    'High-impact events today',
    "What's coming this week?",
    'Gold & USD news',
  ];

  private pendingContext: { symbol?: string; targetDate?: string; currencies?: string } | null = null;
  protected readonly question = signal<string>('');
  protected readonly loading = signal<boolean>(false);
  protected readonly messages = signal<ChatMessage[]>([]);
  protected readonly history = signal<AiTaskHistoryItem[]>([]);

  constructor() {
    effect(() => {
      if (this.drawer.open()) {
        const prefill = this.drawer.consumePrefill();
        if (prefill) {
          this.pendingContext = {
            symbol: prefill.symbol,
            targetDate: prefill.targetDate,
            currencies: prefill.currencies,
          };
          if (prefill.question) this.question.set(prefill.question);
          if (prefill.autoRun && prefill.question) {
            this.send();
          }
        }
        this.loadHistory();
      }
    });
  }

  protected askQuick(prompt: string): void {
    this.pendingContext = null;
    this.question.set(prompt);
    this.send();
  }

  protected send(): void {
    const q = this.question().trim();
    if (!q || this.loading()) return;

    const ctx = this.pendingContext;
    this.pendingContext = null;

    this.messages.update((list) => [
      ...list,
      { id: `u-${Date.now()}`, role: 'user', text: q },
    ]);
    this.question.set('');
    this.loading.set(true);

    this.aiClient
      .runMarketContext({
        symbol: ctx?.symbol ?? 'XAUUSD',
        targetDate: ctx?.targetDate,
        currencies: ctx?.currencies,
        userQuery: q,
        chatMode: true,
      })
      .subscribe({
        next: (res: AiTaskResponse) => {
          const payload = (res.output_payload ?? {}) as MarketBriefingPayload;
          const summary =
            payload.reply ||
            payload.regime_summary ||
            (payload.market_fact_packet
              ? `Summary isn't available right now, though ${payload.market_fact_packet.source_attributions.length} events and headlines were found.`
              : 'No summary returned.');
          const metaParts = [
            payload.window_label && payload.window_label !== 'chat' ? payload.window_label : null,
            res.provenance && res.provenance.sample_size > 0
              ? `Based on ${res.provenance.sample_size} events & headlines`
              : null,
          ].filter(Boolean);
          this.messages.update((list) => [
            ...list,
            {
              id: res.task_id,
              role: 'assistant',
              text: summary,
              highlights: payload.highlights,
              bullish: payload.bullish_drivers,
              bearish: payload.bearish_drivers,
              riskNote: payload.macro_risk_note,
              meta: metaParts.join(' · '),
            },
          ]);
          this.loading.set(false);
          this.loadHistory();
        },
        error: (err) => {
          const text =
            err?.error?.error_code === 'AI_KILL_SWITCH_ACTIVE'
              ? 'AI analysis is temporarily paused by the administrator.'
              : 'Unable to respond right now. Please try again shortly.';
          this.messages.update((list) => [
            ...list,
            { id: `e-${Date.now()}`, role: 'assistant', text },
          ]);
          this.loading.set(false);
        },
      });
  }

  private loadHistory(): void {
    this.aiClient.getTaskHistory(6).subscribe({
      next: (res) => this.history.set(res.tasks ?? []),
      error: () => this.history.set([]),
    });
  }
}
