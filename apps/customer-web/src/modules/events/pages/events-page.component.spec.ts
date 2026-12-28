import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed, fakeAsync, tick } from '@angular/core/testing';
import { Subject, of } from 'rxjs';
import { EventsApiClient } from '../api/events-api.client';
import { EventDetailDto } from '../types/events.types';
import { EventsPageComponent } from './events-page.component';

describe('EventsPageComponent accessibility & cancel modal (UX-04)', () => {
  let fixture: ComponentFixture<EventsPageComponent>;
  let component: EventsPageComponent;
  let apiSpy: jasmine.SpyObj<EventsApiClient>;

  const registeredEvent: EventDetailDto = {
    id: 'evt-1',
    slug: 'sample-webinar',
    title: 'Sample Webinar',
    description: 'Description',
    eventType: 'webinar',
    status: 'published',
    deliveryMode: 'online',
    startsAtUtc: '2026-12-30T10:00:00Z',
    endsAtUtc: '2026-12-30T12:00:00Z',
    timezone: 'UTC',
    location: null,
    meetingUrl: 'https://zoom.us/j/123456',
    capacity: 20,
    registeredCount: 1,
    availableSeats: 19,
    recordingEnabled: false,
    zoomMeetingId: null,
    createdByUserId: 'admin-1',
    createdAtUtc: '2026-12-01T00:00:00Z',
    updatedAtUtc: '2026-12-01T00:00:00Z',
    sessions: [],
    myRegistration: {
      id: 'reg-1',
      eventId: 'evt-1',
      eventSessionId: null,
      status: 'registered',
      attendanceStatus: 'pending',
      recordingConsentAtUtc: null,
      registeredAtUtc: '2026-12-02T00:00:00Z',
    },
  };

  beforeEach(async () => {
    apiSpy = jasmine.createSpyObj<EventsApiClient>('EventsApiClient', [
      'getEvents',
      'getEventBySlug',
      'register',
      'cancelMyRegistration',
    ]);
    apiSpy.getEvents.and.returnValue(
      of({ items: [registeredEvent], page: 1, pageSize: 20, totalCount: 1 })
    );
    apiSpy.getEventBySlug.and.returnValue(of(registeredEvent));

    await TestBed.configureTestingModule({
      imports: [EventsPageComponent],
      providers: [{ provide: EventsApiClient, useValue: apiSpy }],
    }).compileComponents();

    fixture = TestBed.createComponent(EventsPageComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
    component.selectEvent(registeredEvent);
    fixture.detectChanges();
  });

  function queryButton(text: string): HTMLButtonElement {
    const btn = Array.from(
      fixture.nativeElement.querySelectorAll('button') as NodeListOf<HTMLButtonElement>
    ).find((b) => b.textContent?.trim() === text);
    if (!btn) throw new Error(`Button "${text}" not found`);
    return btn;
  }

  function queryModal(): HTMLElement | null {
    return fixture.nativeElement.querySelector('[role="dialog"]');
  }

  it('associates visible labels with filter controls', () => {
    for (const id of ['customer-events-search', 'customer-events-type', 'customer-events-mode']) {
      expect(fixture.nativeElement.querySelector(`label[for="${id}"]`)).toBeTruthy();
      expect(fixture.nativeElement.querySelector(`#${id}`)).toBeTruthy();
    }
  });

  it('traps focus, closes on Escape without cancelling, and restores trigger focus', fakeAsync(() => {
    const trigger = queryButton('Cancel Registration');
    trigger.click();
    fixture.detectChanges();
    tick();

    const modal = queryModal()!;
    const keepBtn = queryButton('Keep Registration');
    const confirmBtn = queryButton('Confirm Cancellation');

    expect(modal.getAttribute('aria-modal')).toBe('true');
    expect(modal.getAttribute('aria-describedby')).toBe('cancel-modal-desc');
    expect(document.activeElement).toBe(keepBtn);

    modal.dispatchEvent(new KeyboardEvent('keydown', { key: 'Tab', bubbles: true, cancelable: true }));
    expect(document.activeElement).toBe(confirmBtn);

    modal.dispatchEvent(new KeyboardEvent('keydown', { key: 'Tab', bubbles: true, cancelable: true }));
    expect(document.activeElement).toBe(keepBtn);

    modal.dispatchEvent(
      new KeyboardEvent('keydown', { key: 'Tab', shiftKey: true, bubbles: true, cancelable: true })
    );
    expect(document.activeElement).toBe(confirmBtn);

    modal.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true }));
    fixture.detectChanges();

    expect(queryModal()).toBeNull();
    expect(document.activeElement).toBe(trigger);
    expect(apiSpy.cancelMyRegistration).not.toHaveBeenCalled();
  }));

  it('keeps modal open with role="alert" on cancel error, blocks Escape/double submit while loading, and closes on retry', fakeAsync(() => {
    const fail$ = new Subject<void>();
    apiSpy.cancelMyRegistration.and.returnValue(fail$.asObservable());

    queryButton('Cancel Registration').click();
    fixture.detectChanges();
    tick();

    queryButton('Confirm Cancellation').click();
    component.onCancel('evt-1', 'sample-webinar');
    fixture.detectChanges();

    expect(apiSpy.cancelMyRegistration).toHaveBeenCalledTimes(1);
    expect(queryModal()?.getAttribute('aria-busy')).toBe('true');
    expect(queryButton('Keep Registration').disabled).toBeTrue();
    expect(queryButton('Cancelling...').disabled).toBeTrue();

    queryModal()!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true }));
    fixture.detectChanges();
    expect(queryModal()).toBeTruthy();

    fail$.error(new HttpErrorResponse({ status: 409, error: { detail: 'Cancellation window closed.' } }));
    fixture.detectChanges();
    tick();

    expect(queryModal()).toBeTruthy();
    const alerts = fixture.nativeElement.querySelectorAll('[role="alert"]');
    expect(alerts.length).toBe(1);
    expect(alerts[0].textContent.trim()).toBe('Cancellation window closed.');

    apiSpy.cancelMyRegistration.and.returnValue(of(void 0));
    queryButton('Confirm Cancellation').click();
    fixture.detectChanges();

    expect(queryModal()).toBeNull();
  }));

  it('moves initial focus to Keep Registration after render without fakeAsync (UX-09)', async () => {
    const trigger = queryButton('Cancel Registration');
    trigger.focus();
    trigger.click();
    fixture.detectChanges();
    await fixture.whenStable();

    const keepBtn = queryButton('Keep Registration');
    expect(document.activeElement).toBe(keepBtn);

    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true }));
    fixture.detectChanges();
    await fixture.whenStable();

    expect(queryModal()).toBeNull();
    expect(document.activeElement).toBe(trigger);
  });
});
