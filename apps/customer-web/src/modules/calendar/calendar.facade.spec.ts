import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { CalendarFacade } from './calendar.facade';
import { CalendarContentService } from './i18n/calendar-content.service';
import { CalendarDayCount, CalendarEvent, CalendarStatus } from './types/calendar.types';

const highImpactEvent: CalendarEvent = {
  id: 'evt-1',
  startsAtUtc: '2026-01-01T13:30:00.000Z',
  currency: 'USD',
  country: 'US',
  title: { en: 'CPI', es: 'IPC' },
  impact: 'high',
  forecast: '0.3%',
  previous: '0.2%',
  actual: null,
  unit: '%',
  actualOutcome: 'none',
  period: 'Jan',
};

describe('CalendarFacade', () => {
  let facade: CalendarFacade;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        CalendarFacade,
        CalendarContentService,
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    facade = TestBed.inject(CalendarFacade);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  function flushInitial(options: {
    events?: CalendarEvent[];
    days?: CalendarDayCount[];
    next?: CalendarEvent | null;
    status?: CalendarStatus;
  }): void {
    facade.init();
    http
      .expectOne((request) => request.url.endsWith('/calendar/events'))
      .flush(options.events ?? []);
    http
      .expectOne((request) => request.url.endsWith('/calendar/days'))
      .flush(options.days ?? []);
    http
      .expectOne((request) => request.url.endsWith('/calendar/next-high-impact'))
      .flush(options.next ?? null);
    http
      .expectOne((request) => request.url.endsWith('/calendar/status'))
      .flush(options.status ?? { lastReceivedUtc: null, stale: false });
  }

  it('loads events, day counts and the next high-impact event', () => {
    flushInitial({
      events: [highImpactEvent],
      days: [{ date: '2026-01-01', low: 0, medium: 0, high: 1, total: 1 }],
      next: highImpactEvent,
    });

    expect(facade.eventsState().status).toBe('ready');
    expect(facade.groups().length).toBe(1);
    expect(facade.groups()[0].events[0].id).toBe('evt-1');
    expect(facade.currencyOptions()).toEqual(['USD']);
    expect(facade.nextState().data?.id).toBe('evt-1');
    expect(facade.dayTiles().length).toBe(14);
  });

  it('exposes an empty state when no events come back', () => {
    flushInitial({ events: [], days: [], next: null });

    expect(facade.eventsState().status).toBe('ready');
    expect(facade.groups()).toEqual([]);
    expect(facade.nextState().status).toBe('ready');
    expect(facade.nextState().data).toBeNull();
  });

  it('marks sections as errored so the UI can offer a retry', () => {
    facade.init();
    http
      .expectOne((request) => request.url.endsWith('/calendar/events'))
      .flush({}, { status: 500, statusText: 'Server Error' });
    http
      .expectOne((request) => request.url.endsWith('/calendar/days'))
      .flush({}, { status: 500, statusText: 'Server Error' });
    http
      .expectOne((request) => request.url.endsWith('/calendar/next-high-impact'))
      .flush({}, { status: 500, statusText: 'Server Error' });
    http
      .expectOne((request) => request.url.endsWith('/calendar/status'))
      .flush({}, { status: 500, statusText: 'Server Error' });

    expect(facade.eventsState().status).toBe('error');
    expect(facade.daysState().status).toBe('error');
    expect(facade.nextState().status).toBe('error');
  });

  it('surfaces a stale live feed without failing the page', () => {
    flushInitial({
      events: [highImpactEvent],
      status: { lastReceivedUtc: '2026-01-01T10:00:00.000Z', stale: true },
    });

    expect(facade.feedStale()).toBe(true);
    expect(facade.eventsState().status).toBe('ready');
  });

  it('builds currency chips from returned events including unknown currencies', () => {
    flushInitial({
      events: [
        highImpactEvent,
        { ...highImpactEvent, id: 'evt-krw', currency: 'KRW', country: 'KR' },
        { ...highImpactEvent, id: 'evt-xyz', currency: 'XYZ', country: 'XX' },
        { ...highImpactEvent, id: 'evt-zar', currency: 'ZAR', country: 'ZA' },
      ],
      next: highImpactEvent,
    });

    expect(facade.currencyOptions()).toEqual(['KRW', 'USD', 'XYZ', 'ZAR']);
  });

  it('refetches events when a filter changes', () => {
    flushInitial({ events: [highImpactEvent], next: null });

    facade.setImpact('low');
    const request = http.expectOne((candidate) =>
      candidate.url.endsWith('/calendar/events'),
    );
    expect(request.request.params.get('impact')).toBe('low');
    request.flush([]);

    expect(facade.impactFilter()).toBe('low');
    expect(facade.groups()).toEqual([]);
  });
});

