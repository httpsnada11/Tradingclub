import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, Subject, throwError } from 'rxjs';
import { I18nService } from '../../../shared/i18n/i18n.service';
import { ZoomApiClient, ZoomEventListRequest } from '../api/zoom-api.client';
import {
  ZoomEventDetailDto,
  ZoomEventListItemDto,
  ZoomEventSessionDto,
  ZoomEventsPageDto,
} from '../types/zoom.types';
import { zoomTranslations } from '../i18n/zoom.translations';
import { ZoomPageComponent } from './zoom-page.component';

describe('ZoomPageComponent', () => {
  const NOW = new Date(2026, 11, 23, 10, 0, 0);

  let api: jasmine.SpyObj<ZoomApiClient>;
  let fixture: ComponentFixture<ZoomPageComponent>;
  let root: () => HTMLElement;

  function page(items: ZoomEventListItemDto[]): ZoomEventsPageDto {
    return { items, page: 1, pageSize: 100, totalCount: items.length };
  }

  function listItem(seed: {
    id: string;
    slug: string;
    title: string;
    start: Date;
    end: Date;
    deliveryMode?: 'online' | 'offline' | 'hybrid';
  }): ZoomEventListItemDto {
    return {
      id: seed.id,
      slug: seed.slug,
      title: seed.title,
      eventType: 'live',
      deliveryMode: seed.deliveryMode ?? 'online',
      startsAtUtc: seed.start.toISOString(),
      endsAtUtc: seed.end.toISOString(),
      timezone: 'UTC',
      isRegistered: false,
      myRegistrationStatus: null,
    };
  }

  function session(seed: {
    id: string;
    title: string;
    start: Date;
    end: Date;
    hostName?: string | null;
    joinUrl?: string | null;
  }): ZoomEventSessionDto {
    return {
      id: seed.id,
      eventId: 'irrelevant',
      title: seed.title,
      startsAtUtc: seed.start.toISOString(),
      endsAtUtc: seed.end.toISOString(),
      hostName: seed.hostName ?? null,
      joinUrl: seed.joinUrl ?? null,
      sortOrder: 0,
    };
  }

  function detail(seed: {
    id: string;
    slug: string;
    title: string;
    start: Date;
    end: Date;
    sessions: ZoomEventSessionDto[];
    myRegistration?: { status: 'registered' | 'cancelled'; eventSessionId: string | null };
    meetingUrl?: string | null;
  }): ZoomEventDetailDto {
    return {
      id: seed.id,
      slug: seed.slug,
      title: seed.title,
      status: 'published',
      deliveryMode: 'online',
      startsAtUtc: seed.start.toISOString(),
      endsAtUtc: seed.end.toISOString(),
      timezone: 'UTC',
      meetingUrl: seed.meetingUrl ?? null,
      recordingEnabled: false,
      sessions: seed.sessions.map((item) => ({ ...item, eventId: seed.id })),
      myRegistration: seed.myRegistration
        ? {
            id: 'reg-1',
            eventId: seed.id,
            eventSessionId: seed.myRegistration.eventSessionId,
            status: seed.myRegistration.status,
            attendanceStatus: 'pending',
          }
        : null,
    };
  }

  function defaultScenario(): {
    upcoming: ZoomEventListItemDto[];
    recent: ZoomEventListItemDto[];
    details: Record<string, ZoomEventDetailDto>;
  } {
    const liveEvent = detail({
      id: 'ev-live',
      slug: 'live-now-event',
      title: 'Live mentoring',
      start: new Date(2026, 11, 23, 9, 30),
      end: new Date(2026, 11, 23, 11, 30),
      sessions: [
        session({
          id: 'se-live',
          title: 'Live mentoring',
          start: new Date(2026, 11, 23, 9, 30),
          end: new Date(2026, 11, 23, 11, 30),
          hostName: 'Coach Maria',
          joinUrl: 'https://zoom.us/j/123456',
        }),
      ],
      myRegistration: { status: 'registered', eventSessionId: null },
      meetingUrl: 'https://zoom.us/j/123456',
    });

    const dailyClub = detail({
      id: 'ev-daily',
      slug: 'daily-club',
      title: 'Daily club room',
      start: new Date(2026, 11, 21, 9, 0),
      end: new Date(2026, 11, 25, 23, 0),
      sessions: [
        session({
          id: 'se-daily-1',
          title: 'Presentacion DHIS',
          start: new Date(2026, 11, 25, 1, 30),
          end: new Date(2026, 11, 25, 2, 30),
          hostName: 'Ana',
        }),
        session({
          id: 'se-daily-2',
          title: 'Trading para Dummies',
          start: new Date(2026, 11, 25, 5, 30),
          end: new Date(2026, 11, 25, 6, 30),
        }),
      ],
    });

    const futureClose = detail({
      id: 'ev-close',
      slug: 'future-close',
      title: 'New York warmup',
      start: new Date(2026, 11, 23, 17, 30),
      end: new Date(2026, 11, 23, 19, 30),
      sessions: [
        session({
          id: 'se-close',
          title: 'New York warmup',
          start: new Date(2026, 11, 23, 18, 0),
          end: new Date(2026, 11, 23, 19, 0),
        }),
      ],
    });

    const futureFar = detail({
      id: 'ev-far',
      slug: 'future-far',
      title: 'Weekend deep dive',
      start: new Date(2026, 11, 26, 19, 30),
      end: new Date(2026, 11, 26, 21, 30),
      sessions: [
        session({
          id: 'se-far',
          title: 'Weekend deep dive',
          start: new Date(2026, 11, 26, 20, 0),
          end: new Date(2026, 11, 26, 21, 0),
        }),
      ],
    });

    const futureFarRegistered = detail({
      id: 'ev-far-reg',
      slug: 'future-far-reg',
      title: 'Psychology roundtable',
      start: new Date(2026, 11, 26, 11, 30),
      end: new Date(2026, 11, 26, 14, 0),
      sessions: [
        session({
          id: 'se-far-reg',
          title: 'Psychology roundtable',
          start: new Date(2026, 11, 26, 12, 0),
          end: new Date(2026, 11, 26, 13, 30),
        }),
      ],
      myRegistration: { status: 'registered', eventSessionId: null },
      meetingUrl: 'https://zoom.us/j/999888',
    });

    return {
      upcoming: [
        listItem({
          id: 'ev-close',
          slug: 'future-close',
          title: 'New York warmup',
          start: new Date(2026, 11, 23, 17, 30),
          end: new Date(2026, 11, 23, 19, 30),
        }),
        listItem({
          id: 'ev-far',
          slug: 'future-far',
          title: 'Weekend deep dive',
          start: new Date(2026, 11, 26, 19, 30),
          end: new Date(2026, 11, 26, 21, 30),
        }),
        listItem({
          id: 'ev-far-reg',
          slug: 'future-far-reg',
          title: 'Psychology roundtable',
          start: new Date(2026, 11, 26, 11, 30),
          end: new Date(2026, 11, 26, 14, 0),
        }),
        listItem({
          id: 'ev-daily',
          slug: 'daily-club',
          title: 'Daily club room',
          start: new Date(2026, 11, 25, 1, 0),
          end: new Date(2026, 11, 25, 23, 0),
        }),
        listItem({
          id: 'ev-off',
          slug: 'offline-meet',
          title: 'Offline meetup',
          start: new Date(2026, 11, 24, 18, 0),
          end: new Date(2026, 11, 24, 20, 0),
          deliveryMode: 'offline',
        }),
      ],
      recent: [
        listItem({
          id: 'ev-live',
          slug: 'live-now-event',
          title: 'Live mentoring',
          start: new Date(2026, 11, 23, 9, 30),
          end: new Date(2026, 11, 23, 11, 30),
        }),
        listItem({
          id: 'ev-old',
          slug: 'old-event',
          title: 'Old event',
          start: new Date(2026, 11, 22, 9, 0),
          end: new Date(2026, 11, 22, 20, 0),
        }),
        listItem({
          id: 'ev-daily',
          slug: 'daily-club',
          title: 'Daily club room',
          start: new Date(2026, 11, 21, 9, 0),
          end: new Date(2026, 11, 25, 23, 0),
        }),
      ],
      details: {
        'live-now-event': liveEvent,
        'daily-club': dailyClub,
        'future-close': futureClose,
        'future-far': futureFar,
        'future-far-reg': futureFarRegistered,
      },
    };
  }

  function useScenario(scenario: {
    upcoming: ZoomEventListItemDto[];
    recent: ZoomEventListItemDto[];
    details: Record<string, ZoomEventDetailDto>;
  }): void {
    api.listEvents.and.callFake((request: ZoomEventListRequest) =>
      of(page(request.upcoming ? scenario.upcoming : scenario.recent)),
    );
    api.getEventBySlug.and.callFake((slug: string) =>
      scenario.details[slug]
        ? of(scenario.details[slug])
        : throwError(
            () => new HttpErrorResponse({ status: 404, error: { detail: 'not found' } }),
          ),
    );
  }

  function render(): void {
    fixture.detectChanges();
    TestBed.flushEffects();
    fixture.detectChanges();
  }

  function dayButtons(): HTMLButtonElement[] {
    return Array.from(root().querySelectorAll<HTMLButtonElement>('.week-strip .day'));
  }

  function sessionRows(): HTMLElement[] {
    return Array.from(root().querySelectorAll<HTMLElement>('.session-list .session-row'));
  }

  beforeEach(async () => {
    jasmine.clock().install();
    jasmine.clock().mockDate(NOW);

    api = jasmine.createSpyObj<ZoomApiClient>('ZoomApiClient', [
      'listEvents',
      'getEventBySlug',
    ]);
    useScenario(defaultScenario());

    await TestBed.configureTestingModule({
      imports: [ZoomPageComponent],
      providers: [provideRouter([]), { provide: ZoomApiClient, useValue: api }],
    }).compileComponents();

    TestBed.inject(I18nService).register(zoomTranslations);

    fixture = TestBed.createComponent(ZoomPageComponent);
    root = () => fixture.nativeElement as HTMLElement;
  });

  afterEach(() => {
    fixture.destroy();
    jasmine.clock().uninstall();
  });

  it('renders the loading skeleton while sessions are loading', () => {
    api.listEvents.and.returnValue(new Subject<ZoomEventsPageDto>());

    render();

    expect(root().querySelector('.zoom-skeleton')).toBeTruthy();
    const refresh = root().querySelector<HTMLButtonElement>('.top-row .btn-secondary');
    expect(refresh?.disabled).toBeTrue();
    expect(root().querySelector('.live-card')).toBeFalsy();
  });

  it('renders a live session card with a join link when authorized', () => {
    render();

    const card = root().querySelector<HTMLElement>('.live-card');
    expect(card).toBeTruthy();
    expect(card?.querySelector('.live-title')?.textContent?.trim()).toBe('Live mentoring');
    expect(card?.querySelector('.live-meta')?.textContent).toContain('60 min');
    expect(card?.querySelector('.live-meta')?.textContent).toContain('Host: Coach Maria');

    const join = card?.querySelector<HTMLAnchorElement>('a.join-live');
    expect(join?.getAttribute('href')).toBe('https://zoom.us/j/123456');
    expect(join?.getAttribute('target')).toBe('_blank');
    expect(join?.getAttribute('rel')).toContain('noopener');
    expect(join?.textContent?.trim()).toBe('Join live');
  });

  it('does not expose a join link when the user is not registered', () => {
    const scenario = defaultScenario();
    const unregistered = scenario.details['live-now-event'];
    unregistered.myRegistration = null;
    unregistered.meetingUrl = null;
    unregistered.sessions[0].joinUrl = null;
    useScenario(scenario);

    render();

    expect(root().querySelector('a.join-live')).toBeFalsy();
    const liveCard = root().querySelector<HTMLElement>('.live-card');
    expect(liveCard?.querySelector('.pill.neutral')?.textContent?.trim()).toBe(
      'Registration closed',
    );

    const liveRow = sessionRows()[0];
    expect(liveRow.querySelector('a')).toBeFalsy();
    expect(liveRow.querySelector('.pill.neutral')?.textContent?.trim()).toBe(
      'Registration closed',
    );
  });

  it('never renders join links that carry host credentials', () => {
    const scenario = defaultScenario();
    scenario.details['live-now-event'].sessions[0].joinUrl =
      'https://zoom.us/j/123456?zak=host-token';
    scenario.details['live-now-event'].meetingUrl = 'https://zoom.us/s/123456';
    useScenario(scenario);

    render();

    expect(root().querySelector('a.join-live')).toBeFalsy();
    expect(root().querySelectorAll('a[href*="zoom.us"]').length).toBe(0);
  });

  it('disables past days, highlights today and defaults to the first day with sessions', () => {
    render();

    const days = dayButtons();
    expect(days.length).toBe(7);

    expect(days[0].disabled).toBeTrue();
    expect(days[1].disabled).toBeTrue();
    expect(days[0].classList.contains('has-sessions')).toBeFalse();

    expect(days[2].disabled).toBeFalse();
    expect(days[2].classList.contains('today')).toBeTrue();
    expect(days[2].classList.contains('selected')).toBeTrue();
    expect(days[2].getAttribute('aria-pressed')).toBe('true');
    expect(days[2].getAttribute('aria-label')).toBe('Wednesday, December 23 — 2 sessions');

    expect(days[4].classList.contains('has-sessions')).toBeTrue();
    expect(days[5].classList.contains('has-sessions')).toBeTrue();
    expect(days[6].classList.contains('has-sessions')).toBeFalse();
  });

  it('shows the selected day sessions with time, title, duration and status', () => {
    render();

    expect(root().querySelector('.day-heading')?.textContent?.trim()).toBe('Today');

    const rows = sessionRows();
    expect(rows.length).toBe(2);

    expect(rows[0].querySelector('.session-time')?.textContent?.trim()).toBe('09:30 AM');
    expect(rows[0].querySelector('.session-title')?.textContent?.trim()).toBe('Live mentoring');
    expect(rows[0].querySelector('.session-meta')?.textContent).toContain('60 min');

    const join = rows[0].querySelector<HTMLAnchorElement>('a.subtle-action');
    expect(join?.getAttribute('href')).toBe('https://zoom.us/j/123456');
    expect(join?.textContent?.trim()).toBe('Join');

    expect(rows[1].querySelector('.session-time')?.textContent?.trim()).toBe('06:00 PM');
    expect(rows[1].querySelector('.starts-in')?.textContent?.trim()).toBe('Starts in 8h 0m');
  });

  it('switches the session list when another day is selected', () => {
    render();

    const friday = dayButtons()[4];
    friday.click();
    fixture.detectChanges();

    expect(root().querySelector('.day-heading')?.textContent?.trim()).toBe(
      'Friday, December 25',
    );

    const rows = sessionRows();
    expect(rows.length).toBe(2);
    expect(rows[0].querySelector('.session-time')?.textContent?.trim()).toBe('01:30 AM');
    expect(rows[0].querySelector('.session-title')?.textContent?.trim()).toBe(
      'Presentacion DHIS',
    );
    expect(rows[0].querySelector('.session-meta')?.textContent).toContain('60 min');
    expect(rows[0].querySelector('.session-meta')?.textContent).toContain('Host: Ana');

    const register = rows[0].querySelector<HTMLAnchorElement>('a.subtle-action');
    expect(register?.getAttribute('href')).toBe('/events');
    expect(register?.textContent?.trim()).toBe('Register');
  });

  it('falls back to the event meeting url for registered users without a session url', () => {
    render();

    const saturday = dayButtons()[5];
    saturday.click();
    fixture.detectChanges();

    const rows = sessionRows();
    expect(rows.length).toBe(2);

    expect(rows[0].querySelector('.session-time')?.textContent?.trim()).toBe('12:00 PM');
    const join = rows[0].querySelector<HTMLAnchorElement>('a.subtle-action');
    expect(join?.getAttribute('href')).toBe('https://zoom.us/j/999888');
    expect(rows[0].querySelector('.session-meta')?.textContent).toContain('1h 30m');

    expect(rows[1].querySelector('.session-time')?.textContent?.trim()).toBe('08:00 PM');
    expect(rows[1].querySelector('a.subtle-action')?.textContent?.trim()).toBe('Register');
  });

  it('requests only online or hybrid events that are running or upcoming this week', () => {
    render();

    const requestedSlugs = api.getEventBySlug.calls.allArgs().map(([slug]) => slug);
    expect(requestedSlugs.sort()).toEqual(
      ['daily-club', 'future-close', 'future-far', 'future-far-reg', 'live-now-event'].sort(),
    );

    const requests = api.listEvents.calls.allArgs().map(([request]) => request);
    expect(requests.some((request) => request.upcoming === true)).toBeTrue();
    const ongoingRequest = requests.find((request) => request.upcoming !== true);
    expect(ongoingRequest?.from).toBeDefined();
    expect(ongoingRequest?.to).toBeDefined();
  });

  it('defaults to the next day with sessions when today has none', () => {
    const scenario = defaultScenario();
    scenario.details['live-now-event'].sessions = [];
    scenario.details['live-now-event'].meetingUrl = null;
    scenario.details['future-close'].sessions = [];
    useScenario(scenario);

    render();

    expect(root().querySelector('.day-heading')?.textContent?.trim()).toBe(
      'Friday, December 25',
    );
    expect(sessionRows().length).toBe(2);
  });

  it('shows the empty states when nothing is scheduled', () => {
    useScenario({ upcoming: [], recent: [], details: {} });

    render();

    expect(root().querySelector('.live-card')).toBeFalsy();
    expect(root().textContent).toContain('Nothing live right now. Upcoming sessions are below.');
    expect(root().textContent).toContain('No sessions scheduled this week.');
    expect(dayButtons().every((day) => !day.classList.contains('has-sessions'))).toBeTrue();
  });

  it('shows an error state with retry when the events api fails', () => {
    api.listEvents.and.returnValue(
      throwError(() => new HttpErrorResponse({ status: 500, error: { detail: 'Server melted' } })),
    );

    render();

    const message = root().querySelector<HTMLElement>('.state-message');
    expect(message?.getAttribute('role')).toBe('alert');
    expect(message?.textContent).toContain('Server melted');

    useScenario(defaultScenario());
    const initialCalls = api.listEvents.calls.count();
    root().querySelector<HTMLButtonElement>('.state-action')?.click();
    fixture.detectChanges();

    expect(api.listEvents.calls.count()).toBeGreaterThan(initialCalls);
    expect(root().querySelector('.state-message')).toBeFalsy();
  });

  it('reloads sessions when refresh is clicked', () => {
    render();

    let scenario = defaultScenario();
    api.listEvents.and.callFake((request: ZoomEventListRequest) =>
      of(page(request.upcoming ? scenario.upcoming : scenario.recent)),
    );
    api.getEventBySlug.and.callFake((slug: string) =>
      scenario.details[slug]
        ? of(scenario.details[slug])
        : throwError(() => new HttpErrorResponse({ status: 404 })),
    );

    const extraScenario = defaultScenario();
    extraScenario.details['daily-club'].sessions.push(
      session({
        id: 'se-daily-3',
        title: 'Late review',
        start: new Date(2026, 11, 25, 20, 0),
        end: new Date(2026, 11, 25, 21, 0),
      }),
    );
    scenario = extraScenario;

    const initialCalls = api.listEvents.calls.count();
    root().querySelector<HTMLButtonElement>('.top-row .btn-secondary')?.click();
    fixture.detectChanges();
    TestBed.flushEffects();
    fixture.detectChanges();

    expect(api.listEvents.calls.count()).toBeGreaterThan(initialCalls);

    const friday = dayButtons()[4];
    friday.click();
    fixture.detectChanges();

    expect(sessionRows().length).toBe(3);
  });
});
