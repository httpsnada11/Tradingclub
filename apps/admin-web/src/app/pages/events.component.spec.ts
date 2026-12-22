import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed, fakeAsync, tick } from '@angular/core/testing';
import { Subject, of, throwError } from 'rxjs';
import { AdminEventsApiService } from '../events/admin-events-api.service';
import {
  AdminEventDetailDto,
  AdminEventSessionDto,
  AdminEventZoomMeetingDto,
} from '../events/events.types';
import { EventsComponent } from './events.component';

describe('EventsComponent confirmation modals (Ticket 1)', () => {
  let fixture: ComponentFixture<EventsComponent>;
  let component: EventsComponent;
  let apiSpy: jasmine.SpyObj<AdminEventsApiService>;

  const session: AdminEventSessionDto = {
    id: 'sess-1',
    eventId: 'evt-1',
    title: 'Opening Session',
    startsAtUtc: '2026-12-30T10:00:00Z',
    endsAtUtc: '2026-12-30T11:00:00Z',
    hostName: null,
    joinUrl: null,
    sortOrder: 1,
  };

  const eventDetail: AdminEventDetailDto = {
    id: 'evt-1',
    slug: 'london-live',
    title: 'London Live',
    description: null,
    eventType: 'webinar',
    status: 'published',
    deliveryMode: 'online',
    startsAtUtc: '2026-12-30T09:00:00Z',
    endsAtUtc: '2026-12-30T12:00:00Z',
    timezone: 'UTC',
    location: null,
    meetingUrl: null,
    capacity: 20,
    registeredCount: 1,
    availableSeats: 19,
    recordingEnabled: false,
    zoomMeetingId: null,
    createdByUserId: 'admin-1',
    createdAtUtc: '2026-12-01T00:00:00Z',
    updatedAtUtc: '2026-12-01T00:00:00Z',
    sessions: [session],
  };

  const zoomDto: AdminEventZoomMeetingDto = {
    eventId: 'evt-1',
    sessionId: 'sess-1',
    hasLocalLink: true,
    zoomMeetingId: '123456789',
    syncStatus: 'synced',
    lastSyncedAtUtc: '2026-12-20T10:00:00Z',
    lastSyncErrorCode: null,
    topic: 'Opening Session',
    startTime: '2026-12-30T10:00:00',
    duration: 60,
    timezone: 'UTC',
    zoomStatus: 'waiting',
  };

  beforeEach(async () => {
    apiSpy = jasmine.createSpyObj<AdminEventsApiService>('AdminEventsApiService', [
      'getEvents',
      'getEventById',
      'createEvent',
      'updateEvent',
      'createSession',
      'bulkCreateSessions',
      'updateSession',
      'getRegistrations',
      'publishEvent',
      'cancelEvent',
      'deleteSession',
      'getZoomMeeting',
      'createZoomMeeting',
      'updateZoomMeeting',
      'deleteZoomMeeting',
    ]);

    apiSpy.getEvents.and.returnValue(of({ items: [eventDetail], page: 1, pageSize: 20, totalCount: 1 }));
    apiSpy.getEventById.and.returnValue(of(eventDetail));
    apiSpy.getRegistrations.and.returnValue(of({ items: [], page: 1, pageSize: 20, totalCount: 0 }));
    apiSpy.getZoomMeeting.and.returnValue(of(zoomDto));

    await TestBed.configureTestingModule({
      imports: [EventsComponent],
      providers: [{ provide: AdminEventsApiService, useValue: apiSpy }],
    }).compileComponents();

    fixture = TestBed.createComponent(EventsComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
    component.selectEvent(eventDetail);
    fixture.detectChanges();
  });

  function queryButton(text: string): HTMLButtonElement {
    const btn = Array.from(fixture.nativeElement.querySelectorAll('button') as NodeListOf<HTMLButtonElement>).find(
      (b) => b.textContent?.trim() === text
    );
    if (!btn) {
      throw new Error(`Button "${text}" not found`);
    }
    return btn;
  }

  function queryModal(): HTMLElement | null {
    return fixture.nativeElement.querySelector('[role="dialog"]');
  }

  it('keeps Create Zoom modal open while loading and closes it after success', fakeAsync(() => {
    const create$ = new Subject<AdminEventZoomMeetingDto>();
    apiSpy.getZoomMeeting.and.returnValue(
      new Subject<AdminEventZoomMeetingDto>()
    );
    apiSpy.createZoomMeeting.and.returnValue(create$.asObservable());

    component.facade.zoomStates.set({
      'sess-1': { status: 'empty', data: null, error: null },
    });
    component.expandedZoomSessionId.set('sess-1');
    fixture.detectChanges();

    const trigger = queryButton('Create Zoom Meeting');
    trigger.click();
    fixture.detectChanges();
    tick();

    expect(queryModal()).toBeTruthy();
    expect(document.activeElement).toBe(queryButton('Cancel'));

    queryButton('Confirm Create').click();
    // Repeated click / direct call while in flight must not create duplicate requests
    component.executePendingAction();
    fixture.detectChanges();

    expect(apiSpy.createZoomMeeting).toHaveBeenCalledTimes(1);
    expect(queryModal()).toBeTruthy();
    expect(queryModal()?.getAttribute('aria-busy')).toBe('true');
    expect(queryButton('Cancel').disabled).toBeTrue();
    expect(queryButton('Creating...').disabled).toBeTrue();

    // Escape is ignored while request is in progress
    queryModal()!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    fixture.detectChanges();
    expect(queryModal()).toBeTruthy();

    create$.next(zoomDto);
    create$.complete();
    fixture.detectChanges();

    expect(queryModal()).toBeNull();
    expect(component.facade.mutationSuccess()).toBe('Zoom meeting created and synced.');
  }));

  it('keeps Create Zoom modal open and shows error on failure, then closes on Cancel with focus restored', fakeAsync(() => {
    const create$ = new Subject<AdminEventZoomMeetingDto>();
    apiSpy.createZoomMeeting.and.returnValue(create$.asObservable());

    component.facade.zoomStates.set({
      'sess-1': { status: 'empty', data: null, error: null },
    });
    component.expandedZoomSessionId.set('sess-1');
    fixture.detectChanges();

    const trigger = queryButton('Create Zoom Meeting');
    trigger.focus();
    trigger.click();
    fixture.detectChanges();
    tick();

    queryButton('Confirm Create').click();
    fixture.detectChanges();

    create$.error(
      new HttpErrorResponse({
        status: 502,
        error: { detail: 'Zoom rejected the request.' },
      })
    );
    fixture.detectChanges();
    tick();

    expect(queryModal()).toBeTruthy();
    expect(queryModal()?.querySelector('[role="alert"]')?.textContent?.trim()).toBe(
      'Zoom rejected the request.'
    );
    expect(queryButton('Cancel').disabled).toBeFalse();
    expect(queryButton('Confirm Create').disabled).toBeFalse();

    queryButton('Cancel').click();
    fixture.detectChanges();

    expect(queryModal()).toBeNull();
    expect(component.modalError()).toBeNull();
  }));

  it('closes Update Zoom modal on success and restores focus to Update button', fakeAsync(() => {
    const update$ = new Subject<AdminEventZoomMeetingDto>();
    apiSpy.updateZoomMeeting.and.returnValue(update$.asObservable());

    component.expandedZoomSessionId.set('sess-1');
    component.facade.zoomStates.set({
      'sess-1': { status: 'ready', data: zoomDto, error: null },
    });
    fixture.detectChanges();

    const updateBtn = queryButton('Update');
    updateBtn.click();
    fixture.detectChanges();
    tick();

    queryButton('Confirm Update').click();
    fixture.detectChanges();

    update$.next(zoomDto);
    update$.complete();
    fixture.detectChanges();
    tick();

    expect(queryModal()).toBeNull();
    expect(document.activeElement).toBe(updateBtn);
    expect(component.facade.mutationSuccess()).toBe('Zoom meeting updated and synced.');
  }));

  it('keeps Delete Zoom modal open on error and closes it on success', fakeAsync(() => {
    let attempt = 0;
    apiSpy.deleteZoomMeeting.and.callFake(() => {
      attempt++;
      const s$ = new Subject<void>();
      setTimeout(() => {
        if (attempt === 1) {
          s$.error(new HttpErrorResponse({ status: 409, error: { detail: 'Active registrations exist.' } }));
        } else {
          s$.next();
          s$.complete();
        }
      }, 0);
      return s$.asObservable();
    });

    component.expandedZoomSessionId.set('sess-1');
    component.facade.zoomStates.set({
      'sess-1': { status: 'ready', data: zoomDto, error: null },
    });
    fixture.detectChanges();

    queryButton('Delete Zoom').click();
    fixture.detectChanges();
    tick();

    queryButton('Confirm Delete').click();
    fixture.detectChanges();
    tick();
    fixture.detectChanges();

    expect(queryModal()).toBeTruthy();
    expect(queryModal()?.querySelector('[role="alert"]')?.textContent?.trim()).toBe(
      'Active registrations exist.'
    );

    queryButton('Confirm Delete').click();
    fixture.detectChanges();
    tick();
    fixture.detectChanges();

    expect(queryModal()).toBeNull();
    expect(component.facade.mutationSuccess()).toBe('Zoom meeting deleted.');
  }));

  it('handles Cancel Event success and error inside modal', fakeAsync(() => {
    const cancel$ = new Subject<AdminEventDetailDto>();
    apiSpy.cancelEvent.and.returnValue(cancel$.asObservable());

    queryButton('Cancel Event').click();
    fixture.detectChanges();
    tick();

    queryButton('Confirm Cancel Event').click();
    fixture.detectChanges();
    expect(queryButton('Cancelling...').disabled).toBeTrue();

    cancel$.error(new HttpErrorResponse({ status: 409, error: { detail: 'Cannot cancel event right now.' } }));
    fixture.detectChanges();
    tick();

    expect(queryModal()).toBeTruthy();
    expect(queryModal()?.querySelector('[role="alert"]')?.textContent?.trim()).toBe(
      'Cannot cancel event right now.'
    );

    apiSpy.cancelEvent.and.returnValue(of({ ...eventDetail, status: 'cancelled' }));
    queryButton('Confirm Cancel Event').click();
    fixture.detectChanges();

    expect(queryModal()).toBeNull();
    expect(component.facade.mutationSuccess()).toBe('Event cancelled.');
  }));

  it('handles Delete Session error and success inside modal', fakeAsync(() => {
    const delete$ = new Subject<void>();
    apiSpy.deleteSession.and.returnValue(delete$.asObservable());

    queryButton('Delete').click();
    fixture.detectChanges();
    tick();

    expect(queryModal()?.querySelector('#confirm-modal-title')?.textContent?.trim()).toBe('Delete Session?');
    queryButton('Confirm Delete').click();
    fixture.detectChanges();
    expect(queryButton('Deleting...').disabled).toBeTrue();

    delete$.error(new HttpErrorResponse({ status: 409, error: { detail: 'Session has registrations.' } }));
    fixture.detectChanges();
    tick();

    expect(queryModal()).toBeTruthy();
    expect(queryModal()?.querySelector('[role="alert"]')?.textContent?.trim()).toBe(
      'Session has registrations.'
    );

    apiSpy.deleteSession.and.returnValue(of(void 0));
    queryButton('Confirm Delete').click();
    fixture.detectChanges();

    expect(queryModal()).toBeNull();
  }));

  it('traps Tab/Shift+Tab focus and closes on Escape restoring trigger focus', fakeAsync(() => {
    const cancelEventBtn = queryButton('Cancel Event');
    cancelEventBtn.click();
    fixture.detectChanges();
    tick();

    const cancelBtn = queryButton('Cancel');
    const confirmBtn = queryButton('Confirm Cancel Event');
    const modal = queryModal()!;

    expect(document.activeElement).toBe(cancelBtn);

    modal.dispatchEvent(new KeyboardEvent('keydown', { key: 'Tab', bubbles: true, cancelable: true }));
    expect(document.activeElement).toBe(confirmBtn);

    modal.dispatchEvent(new KeyboardEvent('keydown', { key: 'Tab', bubbles: true, cancelable: true }));
    expect(document.activeElement).toBe(cancelBtn);

    modal.dispatchEvent(
      new KeyboardEvent('keydown', { key: 'Tab', shiftKey: true, bubbles: true, cancelable: true })
    );
    expect(document.activeElement).toBe(confirmBtn);

    modal.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true }));
    fixture.detectChanges();

    expect(queryModal()).toBeNull();
    expect(document.activeElement).toBe(cancelEventBtn);
    expect(apiSpy.cancelEvent).not.toHaveBeenCalled();
  }));

  it('converts event form values using selected IANA timezone and displays UTC preview (XM-112)', () => {
    const dubaiEvent = {
      ...eventDetail,
      timezone: 'Asia/Dubai',
      startsAtUtc: '2026-12-30T06:00:00Z',
      endsAtUtc: '2026-12-31T06:00:00Z',
    };
    apiSpy.updateEvent.and.returnValue(of(dubaiEvent));

    component.openEdit(dubaiEvent);
    fixture.detectChanges();

    expect(component.formStartsLocal).toBe('2026-12-30T10:00');
    expect(component.formEndsLocal).toBe('2026-12-31T10:00');
    expect(fixture.nativeElement.textContent).toContain('Starts (Asia/Dubai)');
    expect(fixture.nativeElement.textContent).toContain('Ends (Asia/Dubai)');
    expect(fixture.nativeElement.textContent).toContain('UTC: 2026-12-30T06:00:00Z');
    expect(fixture.nativeElement.textContent).toContain('UTC: 2026-12-31T06:00:00Z');

    component.saveEvent();
    expect(apiSpy.updateEvent).toHaveBeenCalledWith(
      'evt-1',
      jasmine.objectContaining({
        timezone: 'Asia/Dubai',
        startsAtUtc: '2026-12-30T06:00:00Z',
        endsAtUtc: '2026-12-31T06:00:00Z',
      })
    );
  });

  it('blocks saving a skipped spring-forward DST time in Europe/London', () => {
    component.openCreate();
    component.formTitle = 'DST Test';
    component.formSlug = 'dst-test';
    component.formTimezone = 'Europe/London';
    component.formStartsLocal = '2026-03-29T01:30';
    component.formEndsLocal = '2026-03-29T03:00';
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Starts (Europe/London)');
    expect(fixture.nativeElement.textContent).toContain(
      'UTC: Invalid or skipped DST time in Europe/London'
    );

    component.saveEvent();
    fixture.detectChanges();

    expect(apiSpy.createEvent).not.toHaveBeenCalled();
    expect(component.showForm()).toBeTrue();
    expect(component.formError()).toBe(
      'Start time is invalid or does not exist in Europe/London.'
    );
  });

  it('supports online, offline, and hybrid delivery modes in create/edit (Ticket 5)', () => {
    const modeSelect: HTMLSelectElement | null = (() => {
      component.openCreate();
      fixture.detectChanges();
      return fixture.nativeElement.querySelector('select[name="deliveryMode"]');
    })();
    expect(modeSelect).toBeTruthy();
    const values = Array.from(modeSelect!.options).map((o) => o.value);
    expect(values).toEqual(['online', 'offline', 'hybrid']);

    for (const mode of ['online', 'offline', 'hybrid'] as const) {
      apiSpy.createEvent.calls.reset();
      apiSpy.createEvent.and.returnValue(of({ ...eventDetail, deliveryMode: mode }));
      component.openCreate();
      component.formTitle = `Event ${mode}`;
      component.formSlug = `event-${mode}`;
      component.formDelivery = mode;
      component.formTimezone = 'UTC';
      component.formStartsLocal = '2026-12-30T10:00';
      component.formEndsLocal = '2026-12-30T12:00';
      component.saveEvent();
      expect(apiSpy.createEvent).toHaveBeenCalledWith(
        jasmine.objectContaining({ deliveryMode: mode })
      );

      component.openEdit({ ...eventDetail, deliveryMode: mode });
      expect(component.formDelivery).toBe(mode);
    }
  });

  it('preserves existing sortOrder and hostName and omits joinUrl when editing a session (UX-01)', () => {
    const linkedSession: AdminEventSessionDto = {
      ...session,
      hostName: 'Coach A',
      joinUrl: 'https://zoom.us/j/86131647172',
      sortOrder: 3,
    };
    apiSpy.updateSession.and.returnValue(of({ ...linkedSession, title: 'Renamed' }));

    component.startEditSession(linkedSession);
    component.sessTitle = 'Renamed';
    component.sessStart = '2026-12-30T10:15';
    component.sessEnd = '2026-12-30T11:15';
    component.saveSession('evt-1');

    expect(apiSpy.updateSession).toHaveBeenCalledTimes(1);
    const payload = apiSpy.updateSession.calls.mostRecent().args[2];
    expect(payload.title).toBe('Renamed');
    expect(payload.startsAtUtc).toBe('2026-12-30T10:15:00Z');
    expect(payload.endsAtUtc).toBe('2026-12-30T11:15:00Z');
    expect(payload.hostName).toBe('Coach A');
    expect(payload.sortOrder).toBe(3);
    expect('joinUrl' in payload).toBeFalse();
    expect(component.facade.mutationSuccess()).toBe('Session updated.');
  });

  it('keeps default sortOrder: 1 when creating a new session (UX-01)', () => {
    apiSpy.createSession.and.returnValue(of(session));

    component.cancelEditSession();
    component.sessTitle = 'Brand New';
    component.sessStart = '2026-12-30T11:00';
    component.sessEnd = '2026-12-30T11:30';
    component.saveSession('evt-1');

    expect(apiSpy.createSession).toHaveBeenCalledWith('evt-1', {
      title: 'Brand New',
      startsAtUtc: '2026-12-30T11:00:00Z',
      endsAtUtc: '2026-12-30T11:30:00Z',
      sortOrder: 1,
    });
    expect(component.facade.mutationSuccess()).toBe('Session added.');
  });

  // UX-02 — Event form error retention & retry
  it('closes Create Event form on success and shows success banner (UX-02)', () => {
    apiSpy.createEvent.and.returnValue(of({ ...eventDetail, title: 'Created Event' }));
    component.openCreate();
    component.formTitle = 'Created Event';
    component.formSlug = 'created-event';
    component.saveEvent();
    fixture.detectChanges();

    expect(component.showForm()).toBeFalse();
    expect(component.formError()).toBeNull();
    expect(component.facade.mutationSuccess()).toBe('Event "Created Event" created as draft.');
  });

  it('retains all values and shows field errors on Create Event 400 and 500, prevents duplicate submit, and closes on retry (UX-02)', () => {
    const firstAttempt$ = new Subject<AdminEventDetailDto>();
    apiSpy.createEvent.and.returnValue(firstAttempt$.asObservable());

    component.openCreate();
    component.formTitle = 'My Webinar';
    component.formSlug = 'bad slug';
    component.formDescription = 'Important description';
    component.formType = 'live';
    component.formDelivery = 'hybrid';
    component.formTimezone = 'Asia/Dubai';
    component.formStartsLocal = '2026-12-30T10:00';
    component.formEndsLocal = '2026-12-30T12:00';
    component.formUnlimited = false;
    component.formCapacity = 42;
    component.formRecording = true;

    component.saveEvent();
    component.saveEvent(); // duplicate submit must be ignored
    expect(apiSpy.createEvent).toHaveBeenCalledTimes(1);

    firstAttempt$.error(
      new HttpErrorResponse({
        status: 400,
        error: { errors: { slug: ['Slug format is invalid.'] } },
      })
    );
    fixture.detectChanges();

    expect(component.showForm()).toBeTrue();
    expect(component.formTitle).toBe('My Webinar');
    expect(component.formSlug).toBe('bad slug');
    expect(component.formDescription).toBe('Important description');
    expect(component.formType).toBe('live');
    expect(component.formDelivery).toBe('hybrid');
    expect(component.formTimezone).toBe('Asia/Dubai');
    expect(component.formStartsLocal).toBe('2026-12-30T10:00');
    expect(component.formEndsLocal).toBe('2026-12-30T12:00');
    expect(component.formCapacity).toBe(42);
    expect(component.formRecording).toBeTrue();
    expect(component.formError()).toContain('Slug format is invalid.');
    expect(component.getFieldError(component.formFieldErrors(), 'slug')).toBe('Slug format is invalid.');

    // HTTP 500 keeps form open with safe non-technical message
    const secondAttempt$ = new Subject<AdminEventDetailDto>();
    apiSpy.createEvent.and.returnValue(secondAttempt$.asObservable());
    component.formSlug = 'my-webinar';
    component.saveEvent();
    secondAttempt$.error(new HttpErrorResponse({ status: 500, statusText: 'Internal Server Error' }));
    fixture.detectChanges();

    expect(component.showForm()).toBeTrue();
    expect(component.formSlug).toBe('my-webinar');
    expect(component.formError()).toBe('Failed to create event. Please try again shortly.');

    // Successful retry closes form and clears errors
    apiSpy.createEvent.and.returnValue(of({ ...eventDetail, title: 'My Webinar', slug: 'my-webinar' }));
    component.saveEvent();
    fixture.detectChanges();

    expect(component.showForm()).toBeFalse();
    expect(component.formError()).toBeNull();
    expect(component.facade.mutationSuccess()).toBe('Event "My Webinar" created as draft.');
  });

  it('retains all values and editingId on Edit Event 400 and network failure (UX-02)', () => {
    component.openEdit({ ...eventDetail, description: 'Saved desc' });
    component.formTitle = 'Updated Title';
    component.formDescription = 'Updated desc';

    const bad$ = new Subject<AdminEventDetailDto>();
    apiSpy.updateEvent.and.returnValue(bad$.asObservable());
    component.saveEvent();
    bad$.error(
      new HttpErrorResponse({
        status: 400,
        error: { errors: { sessions: ['Session s1 falls outside the event time window.'] } },
      })
    );
    fixture.detectChanges();

    expect(component.showForm()).toBeTrue();
    expect(component.editingId()).toBe('evt-1');
    expect(component.formTitle).toBe('Updated Title');
    expect(component.formDescription).toBe('Updated desc');
    expect(component.formError()).toContain('Session s1 falls outside the event time window.');

    // Network error (status 0)
    const net$ = new Subject<AdminEventDetailDto>();
    apiSpy.updateEvent.and.returnValue(net$.asObservable());
    component.saveEvent();
    net$.error(new HttpErrorResponse({ status: 0, statusText: 'Unknown Error' }));
    fixture.detectChanges();

    expect(component.showForm()).toBeTrue();
    expect(component.editingId()).toBe('evt-1');
    expect(component.formError()).toBe(
      'Unable to reach the server. Please check your connection and try again.'
    );
  });

  // UX-02 — Session form error retention, duplicate-submit guard & UX-01 preservation
  it('retains session values on Create Session 400, prevents duplicate submit, and clears on retry (UX-02)', () => {
    const attempt$ = new Subject<AdminEventSessionDto>();
    apiSpy.createSession.and.returnValue(attempt$.asObservable());

    component.cancelEditSession();
    component.sessTitle = 'Valid Window Session';
    component.sessStart = '2026-12-30T10:00';
    component.sessEnd = '2026-12-30T11:00';

    component.saveSession('evt-1');
    component.saveSession('evt-1'); // duplicate blocked
    expect(apiSpy.createSession).toHaveBeenCalledTimes(1);

    attempt$.error(
      new HttpErrorResponse({
        status: 400,
        error: { errors: { range: ['session must be within the event time window.'] } },
      })
    );
    fixture.detectChanges();

    expect(component.sessTitle).toBe('Valid Window Session');
    expect(component.sessStart).toBe('2026-12-30T10:00');
    expect(component.sessEnd).toBe('2026-12-30T11:00');
    expect(component.sessionError()).toContain('session must be within the event time window.');

    apiSpy.createSession.and.returnValue(of(session));
    component.sessStart = '2026-12-30T10:30';
    component.sessEnd = '2026-12-30T11:30';
    component.saveSession('evt-1');
    fixture.detectChanges();

    expect(component.sessTitle).toBe('');
    expect(component.sessStart).toBe('');
    expect(component.sessEnd).toBe('');
    expect(component.sessionError()).toBeNull();
    expect(component.facade.mutationSuccess()).toBe('Session added.');
  });

  it('retains edit context, sortOrder, hostName, and omitted joinUrl across Edit Session 400 and network failure (UX-02 + UX-01)', () => {
    const linkedSession: AdminEventSessionDto = {
      ...session,
      hostName: 'Coach B',
      joinUrl: 'https://zoom.us/j/777777',
      sortOrder: 4,
    };
    component.startEditSession(linkedSession);
    component.sessTitle = 'Edited Title';
    component.sessStart = '2026-12-30T10:30';
    component.sessEnd = '2026-12-30T11:30';

    const fail400$ = new Subject<AdminEventSessionDto>();
    apiSpy.updateSession.and.returnValue(fail400$.asObservable());
    component.saveSession('evt-1');
    fail400$.error(
      new HttpErrorResponse({
        status: 400,
        error: { errors: { range: ['endsAtUtc must be after startsAtUtc.'] } },
      })
    );
    fixture.detectChanges();

    expect(component.editingSessionId()).toBe('sess-1');
    expect(component.sessTitle).toBe('Edited Title');
    expect(component.sessionError()).toContain('endsAtUtc must be after startsAtUtc.');

    const netFail$ = new Subject<AdminEventSessionDto>();
    apiSpy.updateSession.and.returnValue(netFail$.asObservable());
    component.saveSession('evt-1');
    netFail$.error(new HttpErrorResponse({ status: 0, statusText: 'Unknown Error' }));
    fixture.detectChanges();

    expect(component.editingSessionId()).toBe('sess-1');
    expect(component.sessionError()).toBe(
      'Unable to reach the server. Please check your connection and try again.'
    );

    // Retry succeeds and still preserves UX-01 metadata
    apiSpy.updateSession.and.returnValue(of({ ...linkedSession, title: 'Edited Title' }));
    component.saveSession('evt-1');
    fixture.detectChanges();

    const retryPayload = apiSpy.updateSession.calls.mostRecent().args[2];
    expect(retryPayload.hostName).toBe('Coach B');
    expect(retryPayload.sortOrder).toBe(4);
    expect('joinUrl' in retryPayload).toBeFalse();
    expect(component.editingSessionId()).toBeNull();
    expect(component.sessionError()).toBeNull();
    expect(component.facade.mutationSuccess()).toBe('Session updated.');
  });

  it('shows Auto Generate Sessions only when event has zero sessions, supports preview edit, error retention, and bulk create', () => {
    const emptyEvent = { ...eventDetail, sessions: [] };
    apiSpy.getEventById.and.returnValue(of(emptyEvent));
    component.selectEvent(emptyEvent);
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Auto Generate Sessions');

    component.generatorCount = 3;
    component.generateSessionsPreview(emptyEvent.startsAtUtc, emptyEvent.endsAtUtc);
    fixture.detectChanges();

    expect(component.generatedSessions().length).toBe(3);
    expect(component.generatorTotalMinutes()).toBe(180);

    // Edit title in preview
    component.generatedSessions.update((rows) =>
      rows.map((r, i) => (i === 0 ? { ...r, title: 'Kickoff' } : r))
    );

    const fail$ = new Subject<AdminEventSessionDto[]>();
    apiSpy.bulkCreateSessions.and.returnValue(fail$.asObservable());
    component.createGeneratedSessions(emptyEvent.id, emptyEvent.startsAtUtc, emptyEvent.endsAtUtc);
    fail$.error(new HttpErrorResponse({ status: 409, error: { detail: 'Event already has sessions.' } }));
    fixture.detectChanges();

    expect(component.generatedSessions().length).toBe(3);
    expect(component.generatorError()).toBe('Event already has sessions.');

    apiSpy.bulkCreateSessions.and.returnValue(of([session, session, session]));
    component.createGeneratedSessions(emptyEvent.id, emptyEvent.startsAtUtc, emptyEvent.endsAtUtc);
    fixture.detectChanges();

    expect(apiSpy.bulkCreateSessions.calls.mostRecent().args[1][0].title).toBe('Kickoff');
    expect(component.generatedSessions().length).toBe(0);
    expect(component.facade.mutationSuccess()).toBe('Created 3 session(s).');

    // Hidden when event already has sessions
    apiSpy.getEventById.and.returnValue(of(eventDetail));
    component.selectEvent(eventDetail);
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).not.toContain('Auto Generate Sessions');
  });

  // UX-03 — Event-timezone session pickers & client-side window validation
  it('converts session edit/create times in event timezone (Asia/Dubai) and allows exact boundaries (UX-03)', () => {
    const dubaiEvent: AdminEventDetailDto = {
      ...eventDetail,
      timezone: 'Asia/Dubai',
      startsAtUtc: '2026-12-30T06:00:00Z', // 10:00 AM Dubai
      endsAtUtc: '2026-12-30T09:00:00Z',   // 1:00 PM Dubai
      sessions: [
        {
          ...session,
          startsAtUtc: '2026-12-30T07:00:00Z', // 11:00 AM Dubai
          endsAtUtc: '2026-12-30T08:00:00Z',   // 12:00 PM Dubai
          sortOrder: 2,
          hostName: 'Dubai Host',
        },
      ],
    };
    apiSpy.getEventById.and.returnValue(of(dubaiEvent));
    apiSpy.updateSession.and.returnValue(of(dubaiEvent.sessions[0]));
    component.selectEvent(dubaiEvent);
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Starts (Asia/Dubai)');
    expect(fixture.nativeElement.textContent).toContain('Ends (Asia/Dubai)');
    expect(fixture.nativeElement.textContent).toContain('Allowed window:');

    // Edit populates in Asia/Dubai wall-clock time
    component.startEditSession(dubaiEvent.sessions[0]);
    expect(component.sessStart).toBe('2026-12-30T11:00');
    expect(component.sessEnd).toBe('2026-12-30T12:00');

    // Exact event boundaries (10:00 AM – 1:00 PM Dubai => 06:00Z – 09:00Z) are allowed
    component.sessStart = '2026-12-30T10:00';
    component.sessEnd = '2026-12-30T13:00';
    component.saveSession('evt-1');

    const payload = apiSpy.updateSession.calls.mostRecent().args[2];
    expect(payload.startsAtUtc).toBe('2026-12-30T06:00:00Z');
    expect(payload.endsAtUtc).toBe('2026-12-30T09:00:00Z');
    expect(payload.sortOrder).toBe(2);
    expect(payload.hostName).toBe('Dubai Host');
  });

  it('blocks invalid session title, end<=start, outside-window, and skipped DST times on frontend (UX-03)', () => {
    // 1. Empty title
    component.cancelEditSession();
    component.sessTitle = '   ';
    component.sessStart = '2026-12-30T10:00';
    component.sessEnd = '2026-12-30T11:00';
    component.saveSession('evt-1');
    expect(apiSpy.createSession).not.toHaveBeenCalled();
    expect(component.sessionError()).toContain('title is required');

    // 2. End before start
    component.sessTitle = 'Bad Range';
    component.sessStart = '2026-12-30T11:00';
    component.sessEnd = '2026-12-30T10:00';
    component.saveSession('evt-1');
    expect(apiSpy.createSession).not.toHaveBeenCalled();
    expect(component.sessionError()).toContain('End time must be after start time.');
    expect(component.sessTitle).toBe('Bad Range');

    // 3. Outside event window (event is 09:00Z – 12:00Z)
    component.sessStart = '2026-12-30T08:59';
    component.sessEnd = '2026-12-30T10:00';
    component.saveSession('evt-1');
    expect(apiSpy.createSession).not.toHaveBeenCalled();
    expect(component.sessionError()).toContain('within the event window');

    // 4. Skipped DST time in Europe/London
    const londonEvent: AdminEventDetailDto = {
      ...eventDetail,
      timezone: 'Europe/London',
      startsAtUtc: '2026-03-29T00:00:00Z',
      endsAtUtc: '2026-03-29T06:00:00Z',
      sessions: [],
    };
    apiSpy.getEventById.and.returnValue(of(londonEvent));
    component.selectEvent(londonEvent);
    fixture.detectChanges();

    component.sessTitle = 'DST Gap';
    component.sessStart = '2026-03-29T01:30';
    component.sessEnd = '2026-03-29T03:00';
    component.saveSession('evt-1');
    expect(apiSpy.createSession).not.toHaveBeenCalled();
    expect(component.sessionError()).toContain('does not exist in Europe/London');
  });

  // UX-04 — Single alert, accessible labels, and friendly session names
  it('renders only a single role="alert" for mapped field validation error (UX-04)', () => {
    const fail$ = new Subject<AdminEventDetailDto>();
    apiSpy.createEvent.and.returnValue(fail$.asObservable());

    component.openCreate();
    component.formTitle = 'Single Alert';
    component.formSlug = 'Bad Slug!';
    component.saveEvent();
    fail$.error(
      new HttpErrorResponse({
        status: 400,
        error: { errors: { slug: ['slug must contain lowercase letters.'] } },
      })
    );
    fixture.detectChanges();

    const alerts = fixture.nativeElement.querySelectorAll('[role="alert"]');
    expect(alerts.length).toBe(1);
    expect(alerts[0].textContent.trim()).toBe('slug must contain lowercase letters.');
    expect(component.showTopMutationError()).toBeFalse();
  });

  it('replaces raw session GUIDs with friendly names and associates labels (UX-04)', () => {
    const msg = "Session 'UX02 Temp Session (bab6acad-85da-4f15-a915-166a2a84f1b1)' falls outside the event time window.";
    expect(component.formatFriendlyMessage(msg)).toBe(
      "Session 'UX02 Temp Session' falls outside the event time window."
    );
    expect(
      component.formatFriendlyMessage("Session ' (bab6acad-85da-4f15-a915-166a2a84f1b1)' is invalid.")
    ).toBe("Session 'Untitled session' is invalid.");

    component.openCreate();
    fixture.detectChanges();
    const expectedIds = [
      'admin-status-filter',
      'admin-type-filter',
      'event-title',
      'event-slug',
      'event-type',
      'event-delivery',
      'event-capacity',
      'event-description',
    ];
    for (const id of expectedIds) {
      expect(fixture.nativeElement.querySelector(`label[for="${id}"]`)).toBeTruthy();
      expect(fixture.nativeElement.querySelector(`#${id}`)).toBeTruthy();
    }
  });

  // UX-07 — Zoom & Publish Polish
  it('hides Zoom toggle and explains why for offline events (UX-07)', () => {
    const offlineEvent: AdminEventDetailDto = { ...eventDetail, deliveryMode: 'offline' };
    apiSpy.getEventById.and.returnValue(of(offlineEvent));
    component.selectEvent(offlineEvent);
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Zoom meetings are not used for offline events.');
    const buttons = Array.from(fixture.nativeElement.querySelectorAll('.session-actions button')) as HTMLButtonElement[];
    expect(buttons.some((b) => b.textContent?.includes('Zoom'))).toBeFalse();
    component.toggleZoom(offlineEvent.id, session.id);
    expect(component.expandedZoomSessionId()).toBeNull();
  });

  it('shows read-only Zoom details and hides mutation actions for cancelled and completed events (UX-07)', () => {
    for (const st of ['cancelled', 'completed'] as const) {
      const ev: AdminEventDetailDto = { ...eventDetail, status: st, deliveryMode: 'online' };
      apiSpy.getEventById.and.returnValue(of(ev));
      component.selectEvent(ev);
      fixture.detectChanges();

      expect(fixture.nativeElement.textContent).toContain(`because this event is ${st}`);
      const viewBtn = Array.from(fixture.nativeElement.querySelectorAll('.session-actions button')).find((b) =>
        (b as HTMLElement).textContent?.includes('View Zoom')
      ) as HTMLButtonElement;
      expect(viewBtn).toBeTruthy();

      viewBtn.click();
      fixture.detectChanges();
      const panelText = fixture.nativeElement.querySelector('.zoom-panel')?.textContent || '';
      expect(panelText).toContain('123456789');
      expect(panelText).not.toContain('Create Zoom Meeting');
      expect(panelText).not.toContain('Delete Zoom');
    }
  });

  it('shows failed Zoom state, retry create action, suppresses duplicate top alert, and redacts secrets (UX-07)', () => {
    expect(
      component.sanitizeZoomErrorText('Auth failed: Bearer abc.def.ghi password=secret123 start_url=https://x?zak=xyz')
    ).toBe('Auth failed: Bearer [redacted] password=[redacted] start_url=[redacted]');

    apiSpy.getZoomMeeting.and.returnValue(
      of({
        ...zoomDto,
        hasLocalLink: false,
        zoomMeetingId: null,
        syncStatus: 'failed',
        lastSyncErrorCode: 'zoom_auth_failed',
      })
    );
    component.selectEvent(eventDetail);
    fixture.detectChanges();
    component.toggleZoom(eventDetail.id, session.id);
    fixture.detectChanges();

    const panel = fixture.nativeElement.querySelector('.zoom-panel') as HTMLElement;
    expect(panel.textContent).toContain('Failed');
    expect(panel.textContent).toContain('zoom_auth_failed');
    expect(panel.textContent).toContain('Retry Create Zoom');

    // Error from getZoomMeeting suppresses duplicate top mutation error
    apiSpy.getZoomMeeting.and.returnValue(
      throwError(() => new HttpErrorResponse({ status: 500, error: { detail: 'Zoom timeout' } }))
    );
    component.facade.mutationError.set('Zoom timeout');
    component.facade.loadZoomMeeting(eventDetail.id, session.id);
    fixture.detectChanges();
    expect(component.showTopMutationError()).toBeFalse();
  });

  it('requires confirmation before publishing, keeps modal open on 400, and prevents double submit (UX-07)', () => {
    const draftEvent: AdminEventDetailDto = { ...eventDetail, status: 'draft', deliveryMode: 'hybrid' };
    apiSpy.getEventById.and.returnValue(of(draftEvent));
    component.selectEvent(draftEvent);
    fixture.detectChanges();

    const pubBtn = Array.from(fixture.nativeElement.querySelectorAll('.header-row button')).find((b) =>
      (b as HTMLElement).textContent?.trim() === 'Publish'
    ) as HTMLButtonElement;
    pubBtn.click();
    fixture.detectChanges();

    const modalText = fixture.nativeElement.querySelector('.modal-card')?.textContent || '';
    expect(modalText).toContain('Publish Event?');
    expect(modalText).toContain(draftEvent.title);
    expect(modalText).toContain('visible to customers');
    expect(modalText).toContain('All sessions must have a synced Zoom meeting');
    expect(apiSpy.publishEvent).not.toHaveBeenCalled();

    // Cancel does not publish
    (fixture.nativeElement.querySelector('.modal-card button.secondary') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(apiSpy.publishEvent).not.toHaveBeenCalled();

    // Reopen and confirm -> error keeps modal open; second click blocked while pending
    pubBtn.click();
    fixture.detectChanges();
    const pending$ = new Subject<AdminEventDetailDto>();
    apiSpy.publishEvent.and.returnValue(pending$.asObservable());

    const confirmBtn = fixture.nativeElement.querySelector('.modal-card button.btn:not(.secondary)') as HTMLButtonElement;
    confirmBtn.click();
    fixture.detectChanges();
    expect(confirmBtn.textContent?.trim()).toBe('Publishing...');
    expect(confirmBtn.disabled).toBeTrue();
    component.executePendingAction();
    expect(apiSpy.publishEvent).toHaveBeenCalledTimes(1);

    pending$.error(new HttpErrorResponse({ status: 400, error: { detail: 'Session missing Zoom link.' } }));
    fixture.detectChanges();
    expect(component.pendingAction()?.type).toBe('publish_event');
    expect(fixture.nativeElement.querySelector('.modal-error')?.textContent).toContain('Session missing Zoom link.');

    // Retry succeeds and closes modal
    apiSpy.publishEvent.and.returnValue(of({ ...draftEvent, status: 'published' }));
    component.executePendingAction();
    fixture.detectChanges();
    expect(component.pendingAction()).toBeNull();
    expect(component.facade.mutationSuccess()).toBe('Event published and visible to customers.');
  });

  // UX-09 — Preserve location, meetingUrl, zoomMeetingId and description on edit
  it('preserves location, meetingUrl, zoomMeetingId and description from Manage -> Edit (UX-09)', () => {
    const richEvent: AdminEventDetailDto = {
      ...eventDetail,
      description: 'Original description',
      location: 'Dubai Marina Room A',
      meetingUrl: 'https://zoom.us/j/123456789',
      zoomMeetingId: '123456789',
    };
    apiSpy.updateEvent.and.returnValue(of({ ...richEvent, title: 'Renamed Title' }));

    component.openEdit(richEvent);
    component.formTitle = 'Renamed Title';
    component.saveEvent();

    const payload = apiSpy.updateEvent.calls.mostRecent().args[1];
    expect(payload.title).toBe('Renamed Title');
    expect(payload.description).toBe('Original description');
    expect(payload.location).toBe('Dubai Marina Room A');
    expect(payload.meetingUrl).toBe('https://zoom.us/j/123456789');
    expect(payload.zoomMeetingId).toBe('123456789');

    // Clearing location on purpose sends null while preserving other hidden fields
    component.openEdit(richEvent);
    component.formLocation = '   ';
    component.saveEvent();
    const clearedPayload = apiSpy.updateEvent.calls.mostRecent().args[1];
    expect(clearedPayload.location).toBeNull();
    expect(clearedPayload.meetingUrl).toBe('https://zoom.us/j/123456789');
    expect(clearedPayload.zoomMeetingId).toBe('123456789');
    expect(clearedPayload.description).toBe('Original description');
  });

  it('fetches full event detail before opening edit form from list DTO (UX-09)', () => {
    const listOnlyItem = {
      id: eventDetail.id,
      slug: eventDetail.slug,
      title: eventDetail.title,
      eventType: eventDetail.eventType,
      status: eventDetail.status,
      deliveryMode: eventDetail.deliveryMode,
      startsAtUtc: eventDetail.startsAtUtc,
      endsAtUtc: eventDetail.endsAtUtc,
      timezone: eventDetail.timezone,
      capacity: eventDetail.capacity,
      registeredCount: eventDetail.registeredCount,
      availableSeats: eventDetail.availableSeats,
      recordingEnabled: eventDetail.recordingEnabled,
    };
    const richEvent: AdminEventDetailDto = {
      ...eventDetail,
      description: 'List-loaded description',
      location: 'Abu Dhabi Hall B',
      meetingUrl: 'https://zoom.us/j/987654321',
      zoomMeetingId: '987654321',
    };
    const detail$ = new Subject<AdminEventDetailDto>();
    apiSpy.getEventById.and.returnValue(detail$.asObservable());
    apiSpy.updateEvent.and.returnValue(of({ ...richEvent, title: 'Updated From List' }));

    component.showForm.set(false);
    component.openEdit(listOnlyItem);
    // Must not open edit form until detail is loaded
    expect(component.showForm()).toBeFalse();

    detail$.next(richEvent);
    detail$.complete();
    expect(component.showForm()).toBeTrue();

    component.formTitle = 'Updated From List';
    component.saveEvent();

    const payload = apiSpy.updateEvent.calls.mostRecent().args[1];
    expect(payload.title).toBe('Updated From List');
    expect(payload.description).toBe('List-loaded description');
    expect(payload.location).toBe('Abu Dhabi Hall B');
    expect(payload.meetingUrl).toBe('https://zoom.us/j/987654321');
    expect(payload.zoomMeetingId).toBe('987654321');
  });
});
