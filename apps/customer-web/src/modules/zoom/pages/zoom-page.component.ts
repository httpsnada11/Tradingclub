import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  OnInit,
  computed,
  effect,
  inject,
  signal,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { ModuleRegistry } from '../../registry/module-registry';
import { I18nService } from '../../../shared/i18n/i18n.service';
import { IconComponent } from '../../../shared/ui/icon/icon.component';
import { SkeletonComponent } from '../../../shared/ui/skeleton/skeleton.component';
import { StateMessageComponent } from '../../../shared/ui/state-message/state-message.component';
import { ZoomFacade } from '../hooks/zoom.facade';
import { ZoomDayView, ZoomSessionView } from '../types/zoom.types';
import {
  addLocalDays,
  formatZoomLongDay,
  formatZoomShortDay,
  formatZoomTime,
  formatZoomWeekdayShort,
  formatStartsIn,
  splitDurationMinutes,
  startsWithinHours,
} from '../utils/zoom-time.util';

@Component({
  selector: 'app-zoom-page',
  standalone: true,
  imports: [RouterLink, IconComponent, SkeletonComponent, StateMessageComponent],
  providers: [ZoomFacade],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="zoom-page">
      <h1 class="sr-only">{{ i18n.t('zoom.title') }}</h1>

      <div class="top-row">
        <button
          type="button"
          class="btn-secondary"
          [disabled]="facade.status() === 'loading'"
          (click)="facade.load()"
        >
          {{ i18n.t('zoom.refresh') }}
        </button>
      </div>

      @if (facade.status() === 'loading') {
        <div class="zoom-skeleton" role="status" aria-live="polite">
          <span class="sr-only">{{ i18n.t('zoom.loading') }}</span>
          <app-skeleton height="72px" radius="16px" />
          <div class="week-skeleton">
            @for (tile of weekSkeletonTiles; track tile) {
              <app-skeleton height="64px" radius="12px" />
            }
          </div>
          <app-skeleton height="52px" radius="16px" />
          <app-skeleton height="52px" radius="16px" />
        </div>
      } @else if (facade.status() === 'error') {
        <app-state-message
          [title]="i18n.t('zoom.loadError')"
          [message]="facade.error() ?? ''"
          tone="error"
          icon="alert"
          [actionLabel]="i18n.t('common.retry')"
          (action)="facade.load()"
        />
      } @else {
        <section aria-labelledby="zoom-live-heading">
          <div class="section-heading">
            <h2 id="zoom-live-heading">{{ i18n.t('zoom.live.heading') }}</h2>
            @if (facade.liveSessions().length > 0) {
              <span class="live-dot" aria-hidden="true"></span>
            }
          </div>

          @if (facade.liveSessions().length > 0) {
            <ul class="live-list">
              @for (session of facade.liveSessions(); track session.key) {
                <li class="live-card">
                  <span class="live-cover" aria-hidden="true">
                    <app-icon name="video" [size]="22" />
                  </span>
                  <div class="live-info">
                    <p class="live-title">{{ session.title }}</p>
                    <p class="live-meta">{{ sessionMeta(session) }}</p>
                  </div>
                  @if (session.joinUrl; as joinUrl) {
                    <a
                      class="btn-primary join-live"
                      [href]="joinUrl"
                      target="_blank"
                      rel="noopener noreferrer"
                    >
                      {{ i18n.t('zoom.live.join') }}
                    </a>
                  } @else {
                    <span class="pill neutral">{{ i18n.t('zoom.live.registerClosed') }}</span>
                  }
                </li>
              }
            </ul>
          } @else {
            <p class="empty-note">{{ i18n.t('zoom.live.empty') }}</p>
          }
        </section>

        <section aria-labelledby="zoom-upcoming-heading">
          <div class="section-heading between">
            <h2 id="zoom-upcoming-heading">{{ i18n.t('zoom.upcoming.heading') }}</h2>
            <span class="week-label">{{ weekLabel() }}</span>
          </div>

          <div class="week-strip" role="group" [attr.aria-label]="i18n.t('zoom.upcoming.heading')">
            @for (day of facade.days(); track day.key) {
              <button
                type="button"
                class="day"
                [class.today]="day.isToday"
                [class.selected]="selectedDayKey() === day.key"
                [class.has-sessions]="day.sessionCount > 0"
                [disabled]="day.isPast"
                [attr.aria-pressed]="selectedDayKey() === day.key"
                [attr.aria-label]="dayAriaLabel(day)"
                (click)="selectDay(day.key)"
              >
                <span class="day-weekday">{{ weekdayLabel(day.date) }}</span>
                <span class="day-number">{{ day.date.getDate() }}</span>
                <span class="day-dot" aria-hidden="true"></span>
              </button>
            }
          </div>

          <div class="day-detail">
            @if (selectedDay(); as day) {
              <p class="day-heading">
                {{ day.isToday ? i18n.t('zoom.week.today') : longDayLabel(day.date) }}
              </p>
            }

            @if (selectedSessions().length > 0) {
              <ul class="session-list">
                @for (session of selectedSessions(); track session.key) {
                  <li class="session-row">
                    <span class="session-time">{{ timeLabel(session.startsAt) }}</span>
                    <div class="session-info">
                      <p class="session-title">{{ session.title }}</p>
                      <p class="session-meta">{{ sessionMeta(session) }}</p>
                    </div>
                    <span class="session-actions">
                      @if (session.joinUrl; as joinUrl) {
                        <a
                          class="subtle-action"
                          [href]="joinUrl"
                          target="_blank"
                          rel="noopener noreferrer"
                        >
                          {{ i18n.t('zoom.session.join') }}
                        </a>
                      } @else if (isLiveSession(session)) {
                        <span class="pill neutral">
                          {{ i18n.t('zoom.live.registerClosed') }}
                        </span>
                      } @else if (startsIn(session); as label) {
                        <span class="starts-in">
                          {{ i18n.t('zoom.session.startsIn', { time: label }) }}
                        </span>
                      } @else if (session.registered) {
                        <span class="pill success">{{ i18n.t('zoom.session.registered') }}</span>
                      } @else {
                        <a
                          class="subtle-action"
                          [routerLink]="eventsLink()"
                          [attr.title]="i18n.t('zoom.session.registerTitle')"
                        >
                          {{ i18n.t('zoom.session.register') }}
                        </a>
                      }
                    </span>
                  </li>
                }
              </ul>
            } @else {
              <p class="empty-note">
                {{
                  facade.hasWeekSessions()
                    ? i18n.t('zoom.week.noSessionsDay')
                    : i18n.t('zoom.week.noSessionsWeek')
                }}
              </p>
            }
          </div>
        </section>
      }
    </div>
  `,
  styles: [
    `
      .zoom-page {
        max-inline-size: 880px;
        margin-inline: auto;
        display: flex;
        flex-direction: column;
        gap: var(--space-8);
      }

      .top-row {
        display: flex;
        justify-content: flex-end;
      }

      h2 {
        margin: 0;
        font-size: var(--font-lg);
        font-weight: 700;
        color: var(--text-primary);
      }

      .section-heading {
        display: flex;
        align-items: center;
        gap: var(--space-2);
        margin-block-end: var(--space-4);
      }

      .section-heading.between {
        justify-content: space-between;
        align-items: baseline;
      }

      .week-label {
        font-size: var(--font-sm);
        color: var(--text-muted);
        font-variant-numeric: tabular-nums;
        white-space: nowrap;
      }

      .live-dot {
        inline-size: 8px;
        block-size: 8px;
        border-radius: 50%;
        background: var(--danger);
        animation: live-pulse 1.6s ease-in-out infinite;
      }

      @keyframes live-pulse {
        0%,
        100% {
          opacity: 1;
        }
        50% {
          opacity: 0.35;
        }
      }

      .live-list {
        list-style: none;
        margin: 0;
        padding: 0;
        display: flex;
        flex-direction: column;
        gap: var(--space-3);
      }

      .live-card {
        display: flex;
        align-items: center;
        gap: var(--space-4);
        padding: var(--space-3) var(--space-4);
        background: var(--bg-surface);
        border: 1px solid var(--border-subtle);
        border-radius: var(--radius-lg);
      }

      .live-card:hover {
        border-color: var(--accent);
      }

      .live-cover {
        flex-shrink: 0;
        inline-size: 56px;
        block-size: 56px;
        border-radius: var(--radius-md);
        display: flex;
        align-items: center;
        justify-content: center;
        color: #fff;
        background:
          radial-gradient(
            120% 90% at 50% 45%,
            color-mix(in srgb, var(--accent) 45%, transparent) 0%,
            transparent 62%
          ),
          linear-gradient(160deg, var(--bg-elevated), var(--bg-primary));
      }

      .live-info {
        flex: 1;
        min-width: 0;
      }

      .live-title {
        margin: 0;
        font-size: var(--font-md);
        font-weight: 600;
        color: var(--text-primary);
        overflow: hidden;
        text-overflow: ellipsis;
        white-space: nowrap;
      }

      .live-meta {
        margin: 2px 0 0;
        font-size: var(--font-sm);
        color: var(--text-secondary);
      }

      .join-live {
        text-decoration: none;
        font-size: var(--font-sm);
        padding: 9px var(--space-4);
        flex-shrink: 0;
      }

      .empty-note {
        margin: 0;
        font-size: var(--font-sm);
        color: var(--text-secondary);
        padding-block: var(--space-5);
      }

      .week-strip {
        display: grid;
        grid-template-columns: repeat(7, 1fr);
        gap: var(--space-1);
      }

      .day {
        font: inherit;
        min-block-size: 64px;
        display: flex;
        flex-direction: column;
        align-items: center;
        justify-content: center;
        gap: 4px;
        padding: var(--space-2) 0;
        background: transparent;
        border: 1px solid transparent;
        border-radius: var(--radius-md);
        color: var(--text-secondary);
        cursor: pointer;
        transition:
          background-color 0.15s ease,
          color 0.15s ease;
      }

      .day:hover:not(:disabled):not(.selected) {
        background: color-mix(in srgb, var(--text-primary) 6%, transparent);
      }

      .day:disabled {
        opacity: 0.35;
        cursor: not-allowed;
      }

      .day.today {
        color: var(--accent);
      }

      .day.selected {
        background: var(--accent);
        border-color: var(--accent);
        color: var(--bg-primary);
      }

      .day-weekday {
        font-size: 10px;
        font-weight: 600;
        text-transform: uppercase;
        letter-spacing: 0.05em;
      }

      .day-number {
        font-size: var(--font-lg);
        font-weight: 600;
        line-height: 1;
      }

      .day-dot {
        inline-size: 4px;
        block-size: 4px;
        border-radius: 50%;
        background: transparent;
      }

      .day.has-sessions .day-dot {
        background: var(--accent);
      }

      .day.selected .day-dot {
        background: var(--bg-primary);
      }

      .day-detail {
        margin-block-start: var(--space-6);
      }

      .day-heading {
        margin: 0 0 var(--space-2);
        font-size: var(--font-xs);
        font-weight: 600;
        text-transform: uppercase;
        letter-spacing: 0.06em;
        color: var(--text-secondary);
      }

      .session-list {
        list-style: none;
        margin: 0;
        padding: 0;
        background: var(--bg-surface);
        border: 1px solid var(--border-subtle);
        border-radius: var(--radius-lg);
        overflow: hidden;
      }

      .session-row {
        display: flex;
        align-items: center;
        gap: var(--space-4);
        padding: var(--space-3) var(--space-4);
      }

      .session-row + .session-row {
        border-top: 1px solid var(--border-subtle);
      }

      .session-time {
        flex-shrink: 0;
        inline-size: 4.75rem;
        font-size: 13px;
        color: var(--text-primary);
        font-variant-numeric: tabular-nums;
      }

      .session-info {
        flex: 1;
        min-width: 0;
      }

      .session-title {
        margin: 0;
        font-size: var(--font-md);
        font-weight: 500;
        color: var(--text-primary);
        overflow: hidden;
        text-overflow: ellipsis;
        white-space: nowrap;
      }

      .session-meta {
        margin: 2px 0 0;
        font-size: var(--font-sm);
        color: var(--text-secondary);
        overflow: hidden;
        text-overflow: ellipsis;
        white-space: nowrap;
      }

      .session-actions {
        flex-shrink: 0;
        display: inline-flex;
        align-items: center;
      }

      .starts-in {
        font-size: var(--font-sm);
        color: var(--accent);
        font-variant-numeric: tabular-nums;
        white-space: nowrap;
      }

      .subtle-action {
        display: inline-flex;
        align-items: center;
        min-block-size: 36px;
        padding: 6px var(--space-3);
        border-radius: var(--radius-sm);
        border: 1px solid var(--border-subtle);
        color: var(--text-primary);
        text-decoration: none;
        font-size: var(--font-sm);
        font-weight: 600;
        white-space: nowrap;
      }

      .subtle-action:hover {
        border-color: var(--accent);
        background: color-mix(in srgb, var(--accent) 10%, transparent);
        color: var(--accent);
      }

      .pill {
        display: inline-flex;
        align-items: center;
        padding: 2px var(--space-2);
        border-radius: var(--radius-xs);
        font-size: var(--font-xs);
        font-weight: 600;
        white-space: nowrap;
        border: 1px solid var(--border-subtle);
        color: var(--text-secondary);
        background: color-mix(in srgb, var(--text-secondary) 12%, transparent);
      }

      .pill.success {
        background: color-mix(in srgb, var(--success) 12%, transparent);
        border-color: color-mix(in srgb, var(--success) 40%, transparent);
        color: var(--success);
      }

      .pill.neutral {
        background: color-mix(in srgb, var(--text-secondary) 12%, transparent);
        border-color: color-mix(in srgb, var(--text-secondary) 35%, transparent);
        color: var(--text-secondary);
      }

      .btn-primary {
        padding: 10px var(--space-4);
        border-radius: var(--radius-xs);
        border: 1px solid transparent;
        background: var(--accent);
        color: var(--bg-primary);
        font-weight: 600;
        cursor: pointer;
      }

      .btn-primary:hover {
        background: var(--accent-hover);
      }

      .btn-secondary {
        padding: var(--space-2) 14px;
        border-radius: var(--radius-xs);
        border: 1px solid var(--border-subtle);
        background: var(--bg-elevated);
        color: var(--text-primary);
        font-weight: 600;
        cursor: pointer;
      }

      .btn-secondary:hover:not(:disabled) {
        background: var(--bg-surface);
        border-color: var(--accent);
      }

      .btn-secondary:disabled {
        opacity: 0.55;
        cursor: not-allowed;
      }

      .zoom-skeleton {
        display: flex;
        flex-direction: column;
        gap: var(--space-3);
      }

      .week-skeleton {
        display: grid;
        grid-template-columns: repeat(7, 1fr);
        gap: var(--space-1);
      }

      @media (max-width: 480px) {
        .day {
          min-block-size: 56px;
        }

        .live-cover {
          inline-size: 44px;
          block-size: 44px;
        }

        .session-row {
          flex-wrap: wrap;
          row-gap: var(--space-1);
        }

        .session-info {
          flex-basis: calc(100% - 5.75rem);
        }

        .session-actions {
          margin-inline-start: auto;
        }
      }
    `,
  ],
})
export class ZoomPageComponent implements OnInit {
  protected readonly i18n = inject(I18nService);
  protected readonly facade = inject(ZoomFacade);
  private readonly registry = inject(ModuleRegistry);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly weekSkeletonTiles = [0, 1, 2, 3, 4, 5, 6];

  protected readonly eventsLink = computed(() => this.registry.routeFor('events') ?? '/events');

  protected readonly selectedDayKey = signal<string | null>(null);

  protected readonly selectedDay = computed(
    () => this.facade.days().find((day) => day.key === this.selectedDayKey()) ?? null,
  );

  protected readonly selectedSessions = computed<readonly ZoomSessionView[]>(() => {
    const day = this.selectedDay();
    if (!day) {
      return [];
    }
    return this.facade.sessionsByDay().get(day.key) ?? [];
  });

  protected readonly weekLabel = computed(() => {
    const locale = this.i18n.locale();
    const start = this.facade.weekStart();
    const end = addLocalDays(start, 6);
    return `${formatZoomShortDay(start, locale)} – ${formatZoomShortDay(end, locale)}`;
  });

  private readonly selectionSync = effect(() => {
    if (this.facade.status() !== 'ready') {
      return;
    }

    const days = this.facade.days();
    const current = this.selectedDayKey();
    if (current && days.some((day) => day.key === current)) {
      return;
    }

    const firstWithSessions = days.find((day) => !day.isPast && day.sessionCount > 0);
    const today = days.find((day) => day.isToday);
    this.selectedDayKey.set((firstWithSessions ?? today ?? days[0])?.key ?? null);
  });

  private readonly onVisibilityChange = (): void => {
    if (document.visibilityState === 'visible' && this.facade.status() === 'ready') {
      this.facade.load();
    }
  };

  ngOnInit(): void {
    this.facade.load();
    this.facade.startTicker();
    document.addEventListener('visibilitychange', this.onVisibilityChange);
    this.destroyRef.onDestroy(() => {
      document.removeEventListener('visibilitychange', this.onVisibilityChange);
      this.facade.stopTicker();
    });
  }

  selectDay(key: string): void {
    this.selectedDayKey.set(key);
  }

  dayAriaLabel(day: ZoomDayView): string {
    return this.i18n.t('zoom.week.dayAria', {
      date: this.longDayLabel(day.date),
      count: day.sessionCount,
    });
  }

  weekdayLabel(date: Date): string {
    return formatZoomWeekdayShort(date, this.i18n.locale()).replace('.', '');
  }

  longDayLabel(date: Date): string {
    return formatZoomLongDay(date, this.i18n.locale());
  }

  timeLabel(date: Date): string {
    return formatZoomTime(date, this.i18n.locale());
  }

  sessionMeta(session: ZoomSessionView): string {
    const duration = splitDurationMinutes(session.durationMinutes);
    const parts: string[] = [
      duration.hours > 0
        ? this.i18n.t('zoom.session.duration.hours', { h: duration.hours, m: duration.minutes })
        : this.i18n.t('zoom.session.duration.minutes', { count: duration.minutes }),
    ];

    if (session.hostName) {
      parts.push(this.i18n.t('zoom.session.host', { name: session.hostName }));
    }

    return parts.join(' · ');
  }

  isLiveSession(session: ZoomSessionView): boolean {
    const now = this.facade.now();
    return session.startsAt.getTime() <= now && session.endsAt.getTime() > now;
  }

  startsIn(session: ZoomSessionView): string | null {
    const now = new Date(this.facade.now());
    if (!startsWithinHours(session.startsAt, now, 24)) {
      return null;
    }
    return formatStartsIn(session.startsAt, now);
  }
}
