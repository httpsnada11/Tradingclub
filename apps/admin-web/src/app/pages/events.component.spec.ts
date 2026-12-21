import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed, fakeAsync, tick } from '@angular/core/testing';
import { Subject, of } from 'rxjs';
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
      'updateSession',
      'getRegistrations',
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
    expect(component.facade.mutationSuccess()).toBe('Zoom meeting created.');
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
    expect(component.facade.mutationSuccess()).toBe('Zoom meeting updated.');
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
    component.sessStart = '2026-12-30T10:15:00Z';
    component.sessEnd = '2026-12-30T11:15:00Z';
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
    component.sessStart = '2026-12-30T11:00:00Z';
    component.sessEnd = '2026-12-30T11:30:00Z';
    component.saveSession('evt-1');

    expect(apiSpy.createSession).toHaveBeenCalledWith('evt-1', {
      title: 'Brand New',
      startsAtUtc: '2026-12-30T11:00:00Z',
      endsAtUtc: '2026-12-30T11:30:00Z',
      sortOrder: 1,
    });
    expect(component.facade.mutationSuccess()).toBe('Session added.');
  });
});
