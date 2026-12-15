import { DestroyRef, Injectable, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { CalendarApiClient } from './api/calendar-api.client';
import { CalendarContentService } from './i18n/calendar-content.service';
import {
  CalendarAnalyseRequestedEvent,
  CalendarDayCount,
  CalendarEvent,
  CalendarStatus,
  ContentLanguage,
  CurrencyFilter,
  ImpactFilter,
  SectionState,
} from './types/calendar.types';
import {
  addDaysToIso,
  generateDateStrip,
  groupEventsByDay,
  localDateKey,
  localDayRangeToUtc,
  todayInTimeZone,
} from './utils/calendar-date.utils';
import { buildCurrencyOptions, filterEvents } from './utils/calendar-event.utils';
import { resolveUserTimeZone } from './utils/time-zone.utils';

const DAY_COUNT = 14;

@Injectable()
export class CalendarFacade {
  private readonly api = inject(CalendarApiClient);
  private readonly content = inject(CalendarContentService);
  private readonly destroyRef = inject(DestroyRef);

  readonly timeZone = resolveUserTimeZone();
  readonly today = todayInTimeZone(new Date(), this.timeZone);
  readonly rangeStart = this.today;
  readonly rangeEnd = addDaysToIso(this.rangeStart, DAY_COUNT - 1);

  private readonly _events = signal<SectionState<CalendarEvent[]>>({
    status: 'loading',
    data: null,
  });
  private readonly _days = signal<SectionState<CalendarDayCount[]>>({
    status: 'loading',
    data: null,
  });
  private readonly _next = signal<SectionState<CalendarEvent | null>>({
    status: 'loading',
    data: null,
  });
  private readonly _currencies = signal<string[]>([]);
  private readonly _status = signal<CalendarStatus | null>(null);

  readonly eventsState = this._events.asReadonly();
  readonly daysState = this._days.asReadonly();
  readonly nextState = this._next.asReadonly();
  readonly status = this._status.asReadonly();

  readonly feedStale = computed(() => this._status()?.stale === true);

  readonly impactFilter = signal<ImpactFilter>('all');
  readonly currencyFilter = signal<CurrencyFilter>('all');
  readonly selectedDate = signal<string>(this.today);

  readonly currencyOptions = computed(() => buildCurrencyOptions(this._currencies()));

  readonly filteredEvents = computed(() =>
    filterEvents(this._events().data ?? [], this.impactFilter(), this.currencyFilter()),
  );

  readonly groups = computed(() =>
    groupEventsByDay(this.filteredEvents(), this.timeZone, this.content.locale()),
  );

  readonly dayTiles = computed(() => {
    const counts = new Map<string, CalendarDayCount>(
      (this._days().data ?? []).map((day) => [day.date, day]),
    );
    return generateDateStrip(this.rangeStart, DAY_COUNT, {
      locale: this.content.locale(),
      timeZone: this.timeZone,
      todayIso: this.today,
      counts,
    });
  });

  readonly analysePayload = computed<CalendarAnalyseRequestedEvent>(() => {
    const date = this.selectedDate();
    return {
      selectedDate: date,
      timeZone: this.timeZone,
      impact: this.impactFilter(),
      currency: this.currencyFilter(),
      eventIds: this.filteredEvents()
        .filter((event) => localDateKey(event.startsAtUtc, this.timeZone) === date)
        .map((event) => event.id),
    };
  });

  init(): void {
    this.reload();
  }

  reload(): void {
    this.loadEvents();
    this.loadDays();
    this.loadNext();
    this.loadStatus();
  }

  setImpact(impact: ImpactFilter): void {
    if (this.impactFilter() === impact) {
      return;
    }
    this.impactFilter.set(impact);
    this.loadEvents();
  }

  setCurrency(currency: CurrencyFilter): void {
    if (this.currencyFilter() === currency) {
      return;
    }
    this.currencyFilter.set(currency);
    this.loadEvents();
  }

  setLanguage(language: ContentLanguage): void {
    this.content.setLanguage(language);
  }

  selectDate(date: string): void {
    this.selectedDate.set(date);
  }

  resetFilters(): void {
    this.impactFilter.set('all');
    this.currencyFilter.set('all');
    this.loadEvents();
  }

  handleNextExpired(): void {
    this.loadNext();
  }

  private loadEvents(): void {
    const { from, to } = localDayRangeToUtc(this.rangeStart, this.rangeEnd, this.timeZone);
    const previous = this._events().data;
    this._events.set({ status: 'loading', data: previous });

    this.api
      .getEvents(
        from,
        to,
        this.impactFilter(),
        this.currencyFilter(),
        this.content.language(),
      )
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (events) => {
          if (events.length > 0) {
            const merged = new Set([
              ...this._currencies(),
              ...events.map((event) => event.currency.toUpperCase()),
            ]);
            this._currencies.set([...merged]);
          }
          this._events.set({ status: 'ready', data: events });
        },
        error: () => {
          this._events.set({ status: 'error', data: null });
        },
      });
  }

  private loadDays(): void {
    const previous = this._days().data;
    this._days.set({ status: 'loading', data: previous });

    this.api
      .getDays(this.rangeStart, this.rangeEnd, this.timeZone)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (days) => this._days.set({ status: 'ready', data: days }),
        error: () => this._days.set({ status: 'error', data: null }),
      });
  }

  private loadNext(): void {
    this._next.set({ status: 'loading', data: this._next().data });

    this.api
      .getNextHighImpact()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (event) => this._next.set({ status: 'ready', data: event }),
        error: () => this._next.set({ status: 'error', data: null }),
      });
  }

  private loadStatus(): void {
    this.api
      .getStatus()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (status) => this._status.set(status),
        error: () => this._status.set(null),
      });
  }
}
