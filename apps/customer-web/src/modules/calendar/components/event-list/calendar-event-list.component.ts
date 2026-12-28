import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  OnInit,
  effect,
  inject,
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { IconComponent } from '../../../../shared/ui/icon/icon.component';
import { CalendarContentService } from '../../i18n/calendar-content.service';
import { CalendarEvent, EventDayGroup } from '../../types/calendar.types';
import { formatLocalTime } from '../../utils/calendar-date.utils';
import {
  ActualOutlook,
  actualOutlook,
  flagFor,
  isPastEvent,
} from '../../utils/calendar-event.utils';

@Component({
  selector: 'app-calendar-event-list',
  standalone: true,
  imports: [IconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="event-list" #list>
      @for (group of groups(); track group.date) {
        <section class="day-group" [attr.data-day]="group.date">
          <h2 class="day-heading" [id]="'day-' + group.date">{{ group.heading }}</h2>
          <ul class="events">
            @for (event of group.events; track event.id) {
              <li class="event-row" [class.past]="isPast(event)">
                <span class="event-time">{{ time(event) }}</span>

                <div class="event-main">
                  <p class="event-title">
                    {{ title(event) }}
                    @if (event.period) {
                      <span class="event-period">({{ event.period }})</span>
                    }
                  </p>
                  <p class="event-meta">
                    <span class="flag" [class.flag-fallback]="isFallbackFlag(event)" aria-hidden="true">{{ flag(event) }}</span>
                    <span class="currency">{{ event.currency }}</span>
                    <span class="dot" aria-hidden="true">&middot;</span>
                    <span>{{ event.country }}</span>
                  </p>
                </div>

                <div class="event-stats">
                  @if (event.forecast) {
                    <span class="stat" [attr.aria-label]="content.t('calendar.event.forecast') + ': ' + event.forecast">
                      <span class="stat-label" aria-hidden="true">F</span>
                      {{ event.forecast }}
                    </span>
                  }
                  @if (event.previous) {
                    <span class="stat" [attr.aria-label]="content.t('calendar.event.previous') + ': ' + event.previous">
                      <span class="stat-label" aria-hidden="true">P</span>
                      {{ event.previous }}
                    </span>
                  }
                  @if (event.actual) {
                    <span class="stat actual" [attr.data-outlook]="outlook(event) ?? 'neutral'" [attr.aria-label]="actualAria(event)">
                      <span class="stat-label" aria-hidden="true">A</span>
                      {{ event.actual }}
                      @if (outlook(event); as direction) {
                        <span class="outlook-arrow" aria-hidden="true">
                          {{ direction === 'better' ? '\u25B2' : '\u25BC' }}
                        </span>
                      }
                    </span>
                  }
                </div>

                <span class="impact-badge" [attr.data-impact]="event.impact">
                  {{ content.impactLabel(event.impact) }}
                </span>

                <button
                  type="button"
                  class="event-ai-btn"
                  [attr.aria-label]="'Analyze ' + title(event) + ' with AI'"
                  (click)="analyzeEvent.emit(event)"
                >
                  <app-icon name="sparkles" [size]="14" />
                </button>
              </li>
            }
          </ul>
        </section>
      }
    </div>
  `,
  styles: [
    `
      :host { display: block; min-width: 0; }
      .event-list { position: relative; max-height: clamp(340px, 60dvh, 640px); overflow-y: auto; padding: 0 var(--space-3) var(--space-3); border-radius: var(--radius-lg); border: 1px solid var(--border-subtle); background: var(--bg-surface); scrollbar-width: none; -ms-overflow-style: none; }
      .event-list::-webkit-scrollbar { display: none; }
      .day-heading { position: sticky; top: 0; z-index: 1; margin: 0; padding: var(--space-3) var(--space-2) var(--space-2); font-size: var(--font-xs); font-weight: 700; letter-spacing: 0.08em; color: var(--text-secondary); background: color-mix(in srgb, var(--bg-surface) 94%, transparent); backdrop-filter: blur(6px); border-bottom: 1px solid var(--border-subtle); }
      .events { list-style: none; margin: 0; padding: 0; }
      .event-row { display: grid; grid-template-columns: 56px minmax(0, 1fr) auto auto auto; align-items: center; gap: var(--space-3); padding: var(--space-3) var(--space-2); border-bottom: 1px solid color-mix(in srgb, var(--border-subtle) 60%, transparent); }
      .event-ai-btn { display: inline-flex; align-items: center; justify-content: center; width: 30px; height: 30px; border-radius: var(--radius-sm); border: 1px solid color-mix(in srgb, var(--accent) 35%, var(--border-subtle)); background: color-mix(in srgb, var(--accent) 10%, var(--bg-elevated)); color: var(--accent); cursor: pointer; }
      .event-ai-btn:hover { background: var(--accent); color: var(--bg-primary); }
      .event-row:last-child { border-bottom: 0; }
      .event-row.past { opacity: 0.62; }
      .event-time { font-size: var(--font-sm); font-weight: 700; font-variant-numeric: tabular-nums; color: var(--text-secondary); white-space: nowrap; }
      .event-main { min-width: 0; }
      .event-title { margin: 0; font-size: var(--font-md); font-weight: 600; line-height: 1.3; overflow-wrap: anywhere; }
      .event-period { margin-inline-start: 6px; font-size: var(--font-xs); font-weight: 500; color: var(--text-muted); }
      .event-meta { display: flex; align-items: center; flex-wrap: wrap; gap: var(--space-1); margin: 2px 0 0; font-size: var(--font-xs); color: var(--text-muted); }
      .flag { font-size: 12px; line-height: 1; }
      .flag.flag-fallback { display: inline-flex; align-items: center; justify-content: center; width: 16px; height: 16px; border-radius: 999px; background: color-mix(in srgb, var(--text-muted) 18%, transparent); font-size: 10px; }
      .currency { font-weight: 700; letter-spacing: 0.04em; color: var(--text-secondary); }
      .dot { color: var(--text-muted); }
      .event-stats { display: flex; align-items: center; gap: var(--space-2); flex-wrap: wrap; }
      .stat { display: inline-flex; align-items: center; gap: 3px; padding: 2px var(--space-2); border-radius: var(--radius-xs); font-size: var(--font-xs); font-variant-numeric: tabular-nums; color: var(--text-secondary); background: var(--bg-elevated); border: 1px solid var(--border-subtle); white-space: nowrap; }
      .stat-label { font-size: 9px; font-weight: 700; color: var(--text-muted); }
      .stat.actual[data-outlook='better'] { color: var(--success); border-color: color-mix(in srgb, var(--success) 40%, var(--border-subtle)); background: color-mix(in srgb, var(--success) 12%, var(--bg-elevated)); }
      .stat.actual[data-outlook='worse'] { color: var(--danger); border-color: color-mix(in srgb, var(--danger) 40%, var(--border-subtle)); background: color-mix(in srgb, var(--danger) 12%, var(--bg-elevated)); }
      .outlook-arrow { font-size: 9px; line-height: 1; }
      .impact-badge { padding: 2px var(--space-2); border-radius: var(--radius-pill); font-size: 10px; font-weight: 700; letter-spacing: 0.05em; text-transform: uppercase; white-space: nowrap; border: 1px solid var(--impact-border); color: var(--impact-color); background: var(--impact-bg); }
      .impact-badge[data-impact='high'] { --impact-color: var(--danger); --impact-border: color-mix(in srgb, var(--danger) 45%, transparent); --impact-bg: color-mix(in srgb, var(--danger) 14%, transparent); }
      .impact-badge[data-impact='medium'] { --impact-color: var(--warning); --impact-border: color-mix(in srgb, var(--warning) 45%, transparent); --impact-bg: color-mix(in srgb, var(--warning) 14%, transparent); }
      .impact-badge[data-impact='low'] { --impact-color: var(--info); --impact-border: color-mix(in srgb, var(--info) 45%, transparent); --impact-bg: color-mix(in srgb, var(--info) 14%, transparent); }
      @media (max-width: 640px) { .event-list { max-height: clamp(300px, 56dvh, 520px); } .event-row { grid-template-columns: 48px minmax(0, 1fr); row-gap: var(--space-2); align-items: start; } .event-time { padding-top: 3px; } .event-stats, .impact-badge { grid-column: 2; justify-self: start; } }
    `,
  ],
})
export class CalendarEventListComponent implements OnInit {
  private readonly destroyRef = inject(DestroyRef);
  private readonly list = viewChild<ElementRef<HTMLElement>>('list');

  protected readonly content = inject(CalendarContentService);

  readonly groups = input.required<EventDayGroup[]>();
  readonly selectedDate = input.required<string>();
  readonly timeZone = input.required<string>();
  readonly analyzeEvent = output<CalendarEvent>();

  private readonly now = signal(Date.now());

  constructor() {
    effect(() => {
      this.selectedDate();
      this.groups();
      queueMicrotask(() => this.scrollToSelected());
    });
  }

  ngOnInit(): void {
    const timer = setInterval(() => this.now.set(Date.now()), 60_000);
    this.destroyRef.onDestroy(() => clearInterval(timer));
  }

  protected time(event: CalendarEvent): string {
    return formatLocalTime(event.startsAtUtc, this.content.locale(), this.timeZone());
  }

  protected title(event: CalendarEvent): string {
    return this.content.language() === 'es' ? event.title.es : event.title.en;
  }

  protected flag(event: CalendarEvent): string {
    return flagFor(event.currency);
  }

  protected isFallbackFlag(event: CalendarEvent): boolean {
    return !/^[A-Z]{3}$/.test(event.currency) || flagFor(event.currency) === '\uD83C\uDF10' && event.currency.toUpperCase() !== 'GLOBAL';
  }

  protected isPast(event: CalendarEvent): boolean {
    return isPastEvent(event, this.now());
  }

  protected outlook(event: CalendarEvent): ActualOutlook {
    return actualOutlook(event);
  }

  protected actualAria(event: CalendarEvent): string {
    const actual = `${this.content.t('calendar.event.actual')}: ${event.actual}`;
    const outlook = this.outlook(event);
    if (outlook === 'better') {
      return `${actual}. ${this.content.t('calendar.event.better')}`;
    }
    if (outlook === 'worse') {
      return `${actual}. ${this.content.t('calendar.event.worse')}`;
    }
    return actual;
  }

  private scrollToSelected(): void {
    const container = this.list()?.nativeElement;
    if (!container) {
      return;
    }
    const date = this.selectedDate();
    const section = container.querySelector<HTMLElement>(`[data-day="${date}"]`);
    if (!section) {
      return;
    }
    container.scrollTo({ top: Math.max(0, section.offsetTop - 4), behavior: 'smooth' });
  }
}
