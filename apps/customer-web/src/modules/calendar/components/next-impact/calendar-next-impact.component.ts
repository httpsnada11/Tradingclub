import { DOCUMENT } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  OnInit,
  computed,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { IconComponent } from '../../../../shared/ui/icon/icon.component';
import { CalendarContentService } from '../../i18n/calendar-content.service';
import { CalendarEvent } from '../../types/calendar.types';
import { formatLocalTime } from '../../utils/calendar-date.utils';
import { flagFor } from '../../utils/calendar-event.utils';
import { countdownMinuteBucket, formatCountdown } from '../../utils/countdown.utils';

@Component({
  selector: 'app-calendar-next-impact',
  standalone: true,
  imports: [IconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="next-card" aria-labelledby="calendar-next-title">
      <div class="next-head">
        <span class="next-icon"><app-icon name="clock" [size]="16" /></span>
        <h2 id="calendar-next-title">{{ content.t('calendar.next.title') }}</h2>
        <span class="impact-badge" [attr.data-impact]="event().impact">
          {{ content.impactLabel(event().impact) }}
        </span>
      </div>

      <div class="next-body">
        <div class="next-main">
          <span class="flag" aria-hidden="true">{{ flag() }}</span>
          <div class="next-text">
            <p class="next-title">{{ title() }}</p>
            <p class="next-meta">
              <span class="currency">{{ event().currency }}</span>
              <span class="dot" aria-hidden="true">·</span>
              <span>{{ content.t('calendar.next.localTime', { time: localTime() }) }}</span>
            </p>
          </div>
        </div>

        <div class="next-count">
          <span class="count-label">{{ content.t('calendar.next.remaining') }}</span>
          <span class="count" aria-hidden="true">{{ countdown() }}</span>
          <span class="visually-hidden" aria-live="polite">{{ liveText() }}</span>
        </div>
      </div>
    </section>
  `,
  styles: [
    `
      :host {
        display: block;
      }

      .next-card {
        position: relative;
        overflow: hidden;
        padding: var(--space-4) var(--space-5);
        border-radius: var(--radius-lg);
        border: 1px solid color-mix(in srgb, var(--accent) 30%, var(--border-subtle));
        background:
          radial-gradient(
            120% 140% at 100% 0%,
            color-mix(in srgb, var(--accent) 16%, transparent) 0%,
            transparent 60%
          ),
          var(--bg-surface);
      }

      .next-head {
        display: flex;
        align-items: center;
        gap: var(--space-2);
        margin-bottom: var(--space-3);
      }

      .next-icon {
        display: inline-flex;
        color: var(--accent);
      }

      .next-head h2 {
        margin: 0;
        font-size: var(--font-xs);
        font-weight: 700;
        letter-spacing: 0.08em;
        text-transform: uppercase;
        color: var(--text-secondary);
      }

      .impact-badge {
        margin-inline-start: auto;
        padding: 2px var(--space-2);
        border-radius: var(--radius-pill);
        font-size: 10px;
        font-weight: 700;
        letter-spacing: 0.05em;
        text-transform: uppercase;
        border: 1px solid var(--impact-border);
        color: var(--impact-color);
        background: var(--impact-bg);
      }

      .impact-badge[data-impact='high'] {
        --impact-color: var(--danger);
        --impact-border: color-mix(in srgb, var(--danger) 45%, transparent);
        --impact-bg: color-mix(in srgb, var(--danger) 14%, transparent);
      }

      .impact-badge[data-impact='medium'] {
        --impact-color: var(--warning);
        --impact-border: color-mix(in srgb, var(--warning) 45%, transparent);
        --impact-bg: color-mix(in srgb, var(--warning) 14%, transparent);
      }

      .impact-badge[data-impact='low'] {
        --impact-color: var(--info);
        --impact-border: color-mix(in srgb, var(--info) 45%, transparent);
        --impact-bg: color-mix(in srgb, var(--info) 14%, transparent);
      }

      .next-body {
        display: flex;
        align-items: center;
        justify-content: space-between;
        gap: var(--space-4);
        flex-wrap: wrap;
      }

      .next-main {
        display: flex;
        align-items: center;
        gap: var(--space-3);
        min-width: 0;
      }

      .flag {
        display: inline-flex;
        align-items: center;
        justify-content: center;
        width: 42px;
        height: 42px;
        flex-shrink: 0;
        border-radius: var(--radius-md);
        background: var(--bg-elevated);
        border: 1px solid var(--border-subtle);
        font-size: 22px;
        line-height: 1;
      }

      .next-text {
        min-width: 0;
      }

      .next-title {
        margin: 0;
        font-size: var(--font-lg);
        font-weight: 700;
        line-height: 1.25;
      }

      .next-meta {
        display: flex;
        align-items: center;
        flex-wrap: wrap;
        gap: var(--space-1);
        margin: var(--space-1) 0 0;
        font-size: var(--font-xs);
        color: var(--text-muted);
      }

      .currency {
        font-weight: 700;
        letter-spacing: 0.04em;
        color: var(--text-secondary);
      }

      .dot {
        color: var(--text-muted);
      }

      .next-count {
        display: flex;
        flex-direction: column;
        align-items: flex-end;
        gap: 2px;
        margin-inline-start: auto;
      }

      .count-label {
        font-size: 10px;
        font-weight: 700;
        letter-spacing: 0.08em;
        text-transform: uppercase;
        color: var(--text-muted);
      }

      .count {
        font-size: var(--font-xl);
        font-weight: 700;
        font-variant-numeric: tabular-nums;
        color: var(--accent);
        white-space: nowrap;
      }

      .visually-hidden {
        position: absolute;
        width: 1px;
        height: 1px;
        padding: 0;
        margin: -1px;
        overflow: hidden;
        clip: rect(0 0 0 0);
        white-space: nowrap;
        border: 0;
      }

      @media (max-width: 640px) {
        .next-card {
          padding: var(--space-4);
        }

        .next-count {
          align-items: flex-start;
          margin-inline-start: 54px;
        }
      }
    `,
  ],
})
export class CalendarNextImpactComponent implements OnInit {
  private readonly document = inject(DOCUMENT);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly content = inject(CalendarContentService);

  readonly event = input.required<CalendarEvent>();
  readonly timeZone = input.required<string>();

  readonly expired = output<void>();

  private readonly now = signal(Date.now());
  private timer: ReturnType<typeof setInterval> | null = null;
  private lastBucket = -1;
  private expirySent = false;

  protected readonly remainingMs = computed(() =>
    Math.max(0, new Date(this.event().startsAtUtc).getTime() - this.now()),
  );
  protected readonly countdown = computed(() => formatCountdown(this.remainingMs()));
  protected readonly liveText = signal('');
  protected readonly title = computed(() => {
    const titles = this.event().title;
    return this.content.language() === 'es' ? titles.es : titles.en;
  });
  protected readonly localTime = computed(() =>
    formatLocalTime(this.event().startsAtUtc, this.content.locale(), this.timeZone()),
  );
  protected readonly flag = computed(() => flagFor(this.event().currency));

  ngOnInit(): void {
    this.tick();
    this.start();
    this.document.addEventListener('visibilitychange', this.handleVisibility);
    this.destroyRef.onDestroy(() => {
      this.stop();
      this.document.removeEventListener('visibilitychange', this.handleVisibility);
    });
  }

  private readonly handleVisibility = (): void => {
    if (this.document.hidden) {
      this.stop();
    } else {
      this.tick();
      this.start();
    }
  };

  private start(): void {
    if (this.timer !== null || this.remainingMs() <= 0) {
      return;
    }
    this.timer = setInterval(() => this.tick(), 1000);
  }

  private stop(): void {
    if (this.timer !== null) {
      clearInterval(this.timer);
      this.timer = null;
    }
  }

  private tick(): void {
    this.now.set(Date.now());
    const remaining = this.remainingMs();
    const bucket = countdownMinuteBucket(remaining);
    if (bucket !== this.lastBucket) {
      this.lastBucket = bucket;
      this.liveText.set(
        this.content.t('calendar.next.countdown', { value: this.countdown() }),
      );
    }
    if (remaining <= 0) {
      this.stop();
      if (!this.expirySent) {
        this.expirySent = true;
        this.expired.emit();
      }
    }
  }
}
