import { HttpErrorResponse } from '@angular/common/http';
import { Injectable, DestroyRef, inject, signal, computed } from '@angular/core';
import { Observable, forkJoin, map, of } from 'rxjs';
import { catchError } from 'rxjs/operators';
import { ZoomApiClient } from '../api/zoom-api.client';
import {
  ZoomDayView,
  ZoomEventDetailDto,
  ZoomEventListItemDto,
  ZoomSessionView,
} from '../types/zoom.types';
import { sanitizeZoomJoinUrl } from '../utils/zoom-join-url.util';
import {
  addLocalDays,
  endOfLocalWeek,
  isLocalDayBefore,
  localDayKey,
  startOfLocalWeek,
} from '../utils/zoom-time.util';

export type ZoomLoadStatus = 'idle' | 'loading' | 'ready' | 'error';

const LIST_PAGE_SIZE = 100;
const MAX_EVENT_DETAILS = 100;
const RECENT_LOOKBACK_DAYS = 30;
const TICKER_INTERVAL_MS = 30_000;

@Injectable()
export class ZoomFacade {
  private readonly api = inject(ZoomApiClient);
  private readonly destroyRef = inject(DestroyRef);

  private readonly _status = signal<ZoomLoadStatus>('idle');
  private readonly _error = signal<string | null>(null);
  private readonly _now = signal(Date.now());
  private readonly _weekStart = signal<Date>(startOfLocalWeek(new Date()));
  private readonly _sessions = signal<readonly ZoomSessionView[]>([]);
  private readonly _sessionsByDay = signal<ReadonlyMap<string, readonly ZoomSessionView[]>>(
    new Map(),
  );
  private loadSequence = 0;
  private tickerId: ReturnType<typeof setInterval> | null = null;

  readonly status = this._status.asReadonly();
  readonly error = this._error.asReadonly();
  readonly now = this._now.asReadonly();
  readonly weekStart = this._weekStart.asReadonly();
  readonly sessionsByDay = this._sessionsByDay.asReadonly();

  readonly liveSessions = computed<readonly ZoomSessionView[]>(() => {
    const now = this._now();
    return this._sessions().filter(
      (session) => session.startsAt.getTime() <= now && session.endsAt.getTime() > now,
    );
  });

  readonly days = computed<readonly ZoomDayView[]>(() => {
    const start = this._weekStart();
    const now = new Date(this._now());
    const byDay = this._sessionsByDay();
    const days: ZoomDayView[] = [];

    for (let index = 0; index < 7; index++) {
      const date = addLocalDays(start, index);
      const key = localDayKey(date);
      days.push({
        key,
        date,
        isToday: key === localDayKey(now),
        isPast: isLocalDayBefore(date, now),
        sessionCount: byDay.get(key)?.length ?? 0,
      });
    }

    return days;
  });

  readonly hasWeekSessions = computed(() => this.days().some((day) => day.sessionCount > 0));

  constructor() {
    this.destroyRef.onDestroy(() => this.stopTicker());
  }

  load(): void {
    this._status.set('loading');
    this._error.set(null);

    const sequence = ++this.loadSequence;
    const nowDate = new Date();
    const weekStart = startOfLocalWeek(nowDate);
    const weekEndMs = endOfLocalWeek(nowDate).getTime();
    const recentFrom = new Date(nowDate.getTime() - RECENT_LOOKBACK_DAYS * 86_400_000);

    let firstListError: string | null = null;
    const captureListError = (err: unknown): Observable<ZoomEventListItemDto[] | null> => {
      if (firstListError === null) {
        firstListError = this.extractError(err);
      }
      return of<ZoomEventListItemDto[] | null>(null);
    };

    const upcoming$ = this.api
      .listEvents({ upcoming: true, sort: 'startsAtAsc', pageSize: LIST_PAGE_SIZE })
      .pipe(map((page) => page.items), catchError(captureListError));

    const ongoing$ = this.api
      .listEvents({
        from: recentFrom.toISOString(),
        to: nowDate.toISOString(),
        sort: 'startsAtDesc',
        pageSize: LIST_PAGE_SIZE,
      })
      .pipe(map((page) => page.items), catchError(captureListError));

    forkJoin({ upcoming: upcoming$, ongoing: ongoing$ }).subscribe({
      next: (lists) => {
        if (sequence !== this.loadSequence) {
          return;
        }

        if (lists.upcoming === null && lists.ongoing === null) {
          this.fail(firstListError);
          return;
        }

        const byId = new Map<string, ZoomEventListItemDto>();
        if (lists.upcoming !== null) {
          for (const item of lists.upcoming) {
            if (item.deliveryMode === 'offline') {
              continue;
            }
            if (new Date(item.startsAtUtc).getTime() > weekEndMs) {
              continue;
            }
            byId.set(item.id, item);
          }
        }
        if (lists.ongoing !== null) {
          for (const item of lists.ongoing) {
            if (item.deliveryMode === 'offline') {
              continue;
            }
            if (new Date(item.endsAtUtc).getTime() <= nowDate.getTime()) {
              continue;
            }
            byId.set(item.id, item);
          }
        }

        const candidates = Array.from(byId.values())
          .sort(
            (a, b) =>
              new Date(a.startsAtUtc).getTime() - new Date(b.startsAtUtc).getTime(),
          )
          .slice(0, MAX_EVENT_DETAILS);

        if (candidates.length === 0) {
          this.publish(nowDate, weekStart, []);
          return;
        }

        let firstDetailError: string | null = null;
        const details$ = candidates.map((candidate) =>
          this.api.getEventBySlug(candidate.slug).pipe(
            catchError((err: unknown) => {
              if (firstDetailError === null) {
                firstDetailError = this.extractError(err);
              }
              return of<ZoomEventDetailDto | null>(null);
            }),
          ),
        );

        forkJoin(details$).subscribe({
          next: (details) => {
            if (sequence !== this.loadSequence) {
              return;
            }

            const loaded = details.filter(
              (detail): detail is ZoomEventDetailDto => detail !== null,
            );

            if (loaded.length === 0) {
              this.fail(firstDetailError);
              return;
            }

            this.publish(nowDate, weekStart, loaded);
          },
          error: (err: unknown) => {
            if (sequence !== this.loadSequence) {
              return;
            }
            this.fail(this.extractError(err));
          },
        });
      },
      error: (err: unknown) => {
        if (sequence !== this.loadSequence) {
          return;
        }
        this.fail(this.extractError(err));
      },
    });
  }

  startTicker(): void {
    if (this.tickerId !== null) {
      return;
    }
    this.tickerId = setInterval(() => this._now.set(Date.now()), TICKER_INTERVAL_MS);
  }

  stopTicker(): void {
    if (this.tickerId === null) {
      return;
    }
    clearInterval(this.tickerId);
    this.tickerId = null;
  }

  private publish(
    nowDate: Date,
    weekStart: Date,
    details: readonly ZoomEventDetailDto[],
  ): void {
    const nowMs = nowDate.getTime();
    const weekEndMs = endOfLocalWeek(nowDate).getTime();
    const sessions: ZoomSessionView[] = [];

    for (const detail of details) {
      if (detail.status !== 'published') {
        continue;
      }

      const registered = detail.myRegistration?.status === 'registered';
      const registeredSessionId = detail.myRegistration?.eventSessionId ?? null;

      for (const session of detail.sessions) {
        const startsAt = new Date(session.startsAtUtc);
        const endsAt = new Date(session.endsAtUtc);
        if (Number.isNaN(startsAt.getTime()) || Number.isNaN(endsAt.getTime())) {
          continue;
        }
        if (startsAt.getTime() >= endsAt.getTime()) {
          continue;
        }
        if (endsAt.getTime() <= nowMs) {
          continue;
        }
        if (startsAt.getTime() > weekEndMs) {
          continue;
        }

        const sessionJoin = sanitizeZoomJoinUrl(session.joinUrl);
        const eventJoin =
          registered && registeredSessionId === null
            ? sanitizeZoomJoinUrl(detail.meetingUrl)
            : null;

        sessions.push({
          key: `${detail.id}:${session.id}`,
          sessionId: session.id,
          eventId: detail.id,
          eventSlug: detail.slug,
          eventTitle: detail.title,
          title: session.title,
          hostName: session.hostName,
          startsAt,
          endsAt,
          durationMinutes: Math.round((endsAt.getTime() - startsAt.getTime()) / 60_000),
          joinUrl: sessionJoin ?? eventJoin,
          registered,
        });
      }
    }

    sessions.sort(
      (a, b) =>
        a.startsAt.getTime() - b.startsAt.getTime() || a.title.localeCompare(b.title),
    );

    const byDay = new Map<string, ZoomSessionView[]>();
    for (const session of sessions) {
      const key = localDayKey(session.startsAt);
      const existing = byDay.get(key);
      if (existing) {
        existing.push(session);
      } else {
        byDay.set(key, [session]);
      }
    }

    this._weekStart.set(weekStart);
    this._sessions.set(sessions);
    this._sessionsByDay.set(byDay);
    this._now.set(nowMs);
    this._status.set('ready');
    this._error.set(null);
  }

  private fail(message: string | null): void {
    this._status.set('error');
    this._error.set(message ?? 'Zoom sessions are unavailable right now. Please try again.');
  }

  private extractError(err: unknown): string {
    if (err instanceof HttpErrorResponse) {
      const detail = (err.error as { detail?: string; error?: string } | null)?.detail;
      return detail || (err.error as { error?: string } | null)?.error || err.message;
    }
    if (err instanceof Error) {
      return err.message;
    }
    return 'Zoom sessions are unavailable right now. Please try again.';
  }
}
