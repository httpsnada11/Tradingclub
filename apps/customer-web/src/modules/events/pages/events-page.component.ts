import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  Injector,
  OnInit,
  ViewChild,
  afterNextRender,
  computed,
  inject,
  signal,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { EventsFacade } from '../hooks/events.facade';
import { DeliveryMode, EventListItemDto, EventType } from '../types/events.types';
import { sanitizeCustomerJoinUrl } from '../utils/event-join-url.util';
import {
  formatEventDateTime,
  formatEventTimeRange,
} from '../utils/event-timezone.util';

@Component({
  selector: 'app-events-page',
  standalone: true,
  imports: [FormsModule],
  providers: [EventsFacade],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="events-page">
      <header class="page-header">
        <div>
          <h1>Events</h1>
          <p class="subtitle">Live coaching sessions, webinars, and community meetups.</p>
        </div>
        <button type="button" class="btn-secondary" (click)="facade.loadEvents()" [disabled]="facade.listState().status === 'loading'">
          Refresh
        </button>
      </header>

      @if (facade.listState().status === 'loading') {
        <div class="state-box" role="status" aria-live="polite">Loading events...</div>
      } @else if (facade.listState().status === 'error') {
        <div class="state-box error" role="alert">{{ facade.listState().error }}</div>
      } @else if (facade.listState().status === 'empty') {
        <div class="state-box">No upcoming events available right now.</div>
      } @else {
        <div class="filters-bar">
          <label class="filter-field" for="customer-events-search">
            <span class="filter-label">Search</span>
            <input
              id="customer-events-search"
              type="text"
              placeholder="Search events by title..."
              [ngModel]="searchQuery()"
              (ngModelChange)="searchQuery.set($event)"
            />
          </label>
          <label class="filter-field" for="customer-events-type">
            <span class="filter-label">Type</span>
            <select id="customer-events-type" [ngModel]="typeFilter()" (ngModelChange)="typeFilter.set($event)">
              <option value="">All Types</option>
              <option value="webinar">Webinar</option>
              <option value="live">Live</option>
              <option value="meetup">Meetup</option>
            </select>
          </label>
          <label class="filter-field" for="customer-events-mode">
            <span class="filter-label">Mode</span>
            <select id="customer-events-mode" [ngModel]="modeFilter()" (ngModelChange)="modeFilter.set($event)">
              <option value="">All Modes</option>
              <option value="online">Online</option>
              <option value="offline">Offline</option>
              <option value="hybrid">Hybrid</option>
            </select>
          </label>
          @if (searchQuery() || typeFilter() || modeFilter()) {
            <button type="button" class="btn-secondary" (click)="clearFilters()">Clear all</button>
          }
          <span class="result-count" role="status" aria-live="polite">{{ filteredEvents().length }} result(s)</span>
        </div>

        @if (filteredEvents().length === 0) {
          <div class="state-box">No events match your filters. Try clearing or adjusting your search.</div>
        } @else {
        <div class="events-layout">
          <div class="events-list">
            @for (ev of filteredEvents(); track ev.id) {
              <button
                type="button"
                class="event-card"
                [class.selected]="selectedSlug() === ev.slug"
                (click)="selectEvent(ev)"
              >
                <div class="card-top">
                  <span class="pill info">{{ ev.eventType }}</span>
                  <span class="pill neutral">{{ ev.deliveryMode }}</span>
                  <span class="seats">
                    @if (ev.availableSeats === null) {
                      Unlimited seats
                    } @else {
                      {{ ev.availableSeats }} / {{ ev.capacity }} seats left
                    }
                  </span>
                </div>
                <h3>{{ ev.title }}</h3>
                <div class="meta">
                  {{ formatEventDateTime(ev.startsAtUtc, ev.timezone, 'medium') }}
                </div>
              </button>
            }
          </div>

          <div class="event-detail">
            @if (!selectedSlug()) {
              <div class="state-box">Select an event to view details and register.</div>
            } @else if (facade.detailState().status === 'loading') {
              <div class="state-box" role="status" aria-live="polite">Loading event details...</div>
            } @else if (facade.detailState().status === 'error') {
              <div class="state-box error" role="alert">{{ facade.detailState().error }}</div>
            } @else if (facade.selectedEvent(); as detail) {
              <div class="detail-card">
                <div class="card-top">
                  <span class="pill info">{{ detail.eventType }}</span>
                  <span class="pill neutral">{{ detail.deliveryMode }}</span>
                  <span [class]="getStatusBadgeClass(detail.status)">{{ detail.status }}</span>
                </div>

                <h2>{{ detail.title }}</h2>
                @if (detail.description) {
                  <p class="desc">{{ detail.description }}</p>
                }

                <div class="info-grid">
                  <div>
                    <span class="lbl">Starts</span>
                    <strong>{{ formatEventDateTime(detail.startsAtUtc, detail.timezone, 'medium') }}</strong>
                  </div>
                  <div>
                    <span class="lbl">Ends</span>
                    <strong>{{ formatEventDateTime(detail.endsAtUtc, detail.timezone, 'medium') }}</strong>
                  </div>
                  <div>
                    <span class="lbl">Seats</span>
                    <strong>
                      @if (detail.availableSeats === null) {
                        Unlimited
                      } @else {
                        {{ detail.availableSeats }} / {{ detail.capacity }} available
                      }
                    </strong>
                  </div>
                  @if (detail.location) {
                    <div>
                      <span class="lbl">Location</span>
                      <strong>{{ detail.location }}</strong>
                    </div>
                  }
                </div>

                @if (detail.sessions.length > 0) {
                  <div class="sessions">
                    <h4>Sessions</h4>
                    @for (s of detail.sessions; track s.id) {
                      <label class="session-row">
                        <input
                          type="radio"
                          name="sessionId"
                          [value]="s.id"
                          [(ngModel)]="selectedSessionId"
                        />
                        <div>
                          <strong>{{ s.title }}</strong>
                          <div class="meta">{{ formatEventTimeRange(s.startsAtUtc, s.endsAtUtc, detail.timezone) }}</div>
                        </div>
                      </label>
                    }
                  </div>
                }

                @if (detail.recordingEnabled) {
                  <label class="consent-row">
                    <input type="checkbox" [(ngModel)]="recordingConsent" />
                    <span>I consent to this session being recorded.</span>
                  </label>
                }

                @if (facade.registrationState().status === 'error' && !showCancelModal()) {
                  <div class="state-box error" role="alert">{{ facade.registrationState().error }}</div>
                }

                @if (detail.myRegistration?.status === 'registered') {
                  <div class="reg-box" role="status" aria-live="polite">
                    <div class="reg-info">
                      <span>Status: <strong>Registered</strong></span>
                      @if (getJoinUrl(detail); as joinUrl) {
                        <a [href]="joinUrl" target="_blank" rel="noopener noreferrer" class="btn-primary join-link">
                          Join Session
                        </a>
                      } @else if (detail.deliveryMode !== 'offline') {
                        <span class="meta">Join link will be available before the session starts.</span>
                      }
                    </div>
                    <button
                      type="button"
                      class="btn-danger"
                      [disabled]="facade.registrationState().status === 'loading'"
                      (click)="openCancelModal($event)"
                    >
                      Cancel Registration
                    </button>
                  </div>
                } @else if (detail.myRegistration?.status === 'cancelled') {
                  <div class="state-box">
                    You previously cancelled your registration for this event. Re-registration is not available.
                  </div>
                } @else {
                  <button
                    type="button"
                    class="btn-primary"
                    [disabled]="
                      facade.registrationState().status === 'loading' ||
                      detail.availableSeats === 0 ||
                      (detail.recordingEnabled && !recordingConsent)
                    "
                    (click)="onRegister(detail.id, detail.slug, detail.recordingEnabled)"
                  >
                    {{
                      facade.registrationState().status === 'loading'
                        ? 'Registering...'
                        : detail.availableSeats === 0
                          ? 'Event Full'
                          : 'Register'
                    }}
                  </button>
                }
              </div>
            }
          </div>
        </div>
        }
      }

      @if (showCancelModal() && facade.selectedEvent(); as detail) {
        <div
          class="modal-backdrop"
          role="dialog"
          aria-modal="true"
          aria-labelledby="cancel-modal-title"
          aria-describedby="cancel-modal-desc"
          [attr.aria-busy]="facade.registrationState().status === 'loading'"
          tabindex="-1"
        >
          <div class="modal-card">
            <h3 id="cancel-modal-title">Cancel Registration?</h3>
            <p id="cancel-modal-desc" class="modal-body">
              You are about to cancel your registration for <strong>{{ detail.title }}</strong>.
              Your seat will be released, and <strong>re-registration is not available</strong> once cancelled.
            </p>
            @if (cancelModalError()) {
              <div class="state-box error modal-error" role="alert">{{ cancelModalError() }}</div>
            }
            <div class="modal-actions">
              <button
                #keepRegBtn
                type="button"
                class="btn-secondary"
                [disabled]="facade.registrationState().status === 'loading'"
                (click)="closeCancelModal()"
              >
                Keep Registration
              </button>
              <button
                #confirmCancelBtn
                type="button"
                class="btn-danger"
                [disabled]="facade.registrationState().status === 'loading'"
                (click)="onCancel(detail.id, detail.slug)"
              >
                {{ facade.registrationState().status === 'loading' ? 'Cancelling...' : 'Confirm Cancellation' }}
              </button>
            </div>
          </div>
        </div>
      }
    </div>
  `,
  styles: [`
    .events-page { padding: var(--space-6, 24px); max-width: 1200px; margin: 0 auto; }
    .page-header { display: flex; justify-content: space-between; align-items: center; gap: var(--space-3, 12px); flex-wrap: wrap; margin-bottom: var(--space-5, 20px); }
    .page-header h1 { margin: 0; font-size: 22px; color: var(--text-primary); }
    .subtitle { margin: var(--space-1, 4px) 0 0; font-size: 13px; color: var(--text-secondary); }
    .events-layout { display: grid; grid-template-columns: 1fr; gap: var(--space-5, 20px); }
    .filters-bar { display: flex; flex-wrap: wrap; align-items: flex-end; gap: 10px; margin-bottom: var(--space-4, 16px); }
    .filter-field { display: flex; flex-direction: column; gap: var(--space-1, 4px); }
    .filter-field:first-child { flex: 1; min-width: 180px; }
    .filter-label { font-size: var(--font-xs, 11px); color: var(--text-secondary); }
    .filters-bar input, .filters-bar select {
      background: var(--bg-primary); color: var(--text-primary); border: 1px solid var(--border-subtle);
      border-radius: var(--radius-xs, 6px); padding: var(--space-2, 8px) var(--space-3, 12px); font-size: 13px;
    }
    .filters-bar input:hover:not(:disabled), .filters-bar select:hover:not(:disabled) { border-color: var(--text-secondary); }
    .filters-bar input::placeholder { color: var(--text-secondary); opacity: 0.78; }
    .modal-error { margin-bottom: 14px; }
    button:focus-visible, a:focus-visible, input:focus-visible, select:focus-visible { outline: 2px solid var(--accent); outline-offset: 2px; }
    .result-count { margin-left: auto; font-size: 12px; color: var(--text-secondary); }
    @media (min-width: 900px) { .events-layout { grid-template-columns: 1fr 1.2fr; } }
    .events-list { display: flex; flex-direction: column; gap: var(--space-3, 12px); }
    .event-card { text-align: left; background: var(--bg-surface); border: 1px solid var(--border-subtle); border-radius: var(--radius-md, 12px); padding: var(--space-4, 16px); cursor: pointer; color: var(--text-primary); }
    .event-card:hover { border-color: var(--accent); background: var(--bg-elevated); }
    .event-card.selected { border-color: var(--accent); background: color-mix(in srgb, var(--accent) 8%, var(--bg-surface)); }
    .event-card h3 { margin: var(--space-2, 8px) 0 var(--space-1, 4px); font-size: 15px; color: var(--text-primary); }
    .card-top { display: flex; align-items: center; gap: var(--space-2, 8px); flex-wrap: wrap; }
    .seats { margin-left: auto; font-size: 12px; color: var(--text-secondary); }
    .meta { font-size: 12px; color: var(--text-secondary); }
    .detail-card { background: var(--bg-surface); border: 1px solid var(--border-subtle); border-radius: var(--radius-md, 12px); padding: var(--space-5, 20px); display: flex; flex-direction: column; gap: 14px; color: var(--text-primary); }
    .detail-card h2 { margin: 0; font-size: 18px; color: var(--text-primary); }
    .desc { margin: 0; font-size: 13px; color: var(--text-secondary); line-height: 1.5; }
    .info-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(160px, 1fr)); gap: var(--space-3, 12px); font-size: 12px; }
    .lbl { display: block; color: var(--text-secondary); margin-bottom: 2px; }
    .sessions h4 { margin: 0 0 var(--space-2, 8px); font-size: 13px; color: var(--text-primary); }
    .session-row { display: flex; align-items: center; gap: 10px; padding: var(--space-2, 8px); border-radius: var(--radius-sm, 8px); background: var(--bg-elevated); border: 1px solid var(--border-subtle); margin-bottom: 6px; cursor: pointer; }
    .session-row:hover { border-color: var(--accent); }
    .consent-row { display: flex; align-items: center; gap: var(--space-2, 8px); font-size: 13px; color: var(--text-primary); cursor: pointer; }
    .reg-box { display: flex; align-items: center; justify-content: space-between; gap: var(--space-3, 12px); flex-wrap: wrap; padding: var(--space-3, 12px); border-radius: var(--radius-sm, 8px); background: color-mix(in srgb, var(--success) 12%, transparent); border: 1px solid color-mix(in srgb, var(--success) 40%, transparent); color: var(--text-primary); }
    .reg-info { display: flex; align-items: center; gap: var(--space-3, 12px); flex-wrap: wrap; }
    .join-link { text-decoration: none; font-size: 12px; padding: 7px var(--space-3, 12px); }
    .state-box { padding: var(--space-4, 16px); border-radius: var(--radius-sm, 8px); background: var(--bg-elevated); border: 1px solid var(--border-subtle); color: var(--text-primary); font-size: 13px; }
    .state-box.error { background: color-mix(in srgb, var(--danger) 10%, transparent); border-color: color-mix(in srgb, var(--danger) 35%, transparent); color: var(--danger); }
    .pill { display: inline-flex; align-items: center; padding: 2px var(--space-2, 8px); border-radius: var(--radius-xs, 6px); font-size: var(--font-xs, 11px); font-weight: 600; white-space: nowrap; border: 1px solid var(--border-subtle); color: var(--text-secondary); background: color-mix(in srgb, var(--text-secondary) 12%, transparent); }
    .pill.info { background: color-mix(in srgb, var(--info) 12%, transparent); border-color: color-mix(in srgb, var(--info) 40%, transparent); color: var(--info); }
    .pill.success { background: color-mix(in srgb, var(--success) 12%, transparent); border-color: color-mix(in srgb, var(--success) 40%, transparent); color: var(--success); }
    .pill.warning { background: color-mix(in srgb, var(--warning) 12%, transparent); border-color: color-mix(in srgb, var(--warning) 40%, transparent); color: var(--warning); }
    .pill.danger { background: color-mix(in srgb, var(--danger) 10%, transparent); border-color: color-mix(in srgb, var(--danger) 35%, transparent); color: var(--danger); }
    .pill.neutral, .pill.muted { background: color-mix(in srgb, var(--text-secondary) 12%, transparent); border-color: color-mix(in srgb, var(--text-secondary) 35%, transparent); color: var(--text-secondary); }
    .btn-primary { padding: 10px var(--space-4, 16px); border-radius: var(--radius-xs, 6px); border: 1px solid transparent; background: var(--accent); color: var(--bg-primary); font-weight: 600; cursor: pointer; }
    .btn-primary:hover:not(:disabled) { background: var(--accent-hover); }
    .btn-primary:disabled { opacity: 0.55; cursor: not-allowed; }
    .btn-secondary { padding: var(--space-2, 8px) 14px; border-radius: var(--radius-xs, 6px); border: 1px solid var(--border-subtle); background: var(--bg-elevated); color: var(--text-primary); font-weight: 600; cursor: pointer; }
    .btn-secondary:hover:not(:disabled) { background: var(--bg-surface); border-color: var(--accent); }
    .btn-secondary:disabled { opacity: 0.55; cursor: not-allowed; }
    .btn-danger { padding: var(--space-2, 8px) 14px; border-radius: var(--radius-xs, 6px); border: 1px solid transparent; background: var(--danger); color: var(--bg-primary); font-weight: 600; cursor: pointer; }
    .btn-danger:hover:not(:disabled) { filter: brightness(1.06); }
    .btn-danger:disabled { opacity: 0.55; cursor: not-allowed; }
    .modal-backdrop { position: fixed; inset: 0; background: color-mix(in srgb, var(--bg-primary) 78%, transparent); display: flex; align-items: center; justify-content: center; padding: var(--space-4, 16px); z-index: 50; }
    .modal-card { max-width: 420px; width: 100%; background: var(--bg-surface); border: 1px solid var(--border-subtle); border-radius: var(--radius-md, 12px); padding: var(--space-5, 20px); color: var(--text-primary); }
    .modal-card h3 { margin: 0 0 var(--space-2, 8px); font-size: 16px; color: var(--text-primary); }
    .modal-body { margin: 0 0 18px; font-size: 13px; line-height: 1.5; color: var(--text-secondary); }
    .modal-actions { display: flex; justify-content: flex-end; gap: 10px; }
  `],
})
export class EventsPageComponent implements OnInit {
  readonly facade = inject(EventsFacade);
  private readonly injector = inject(Injector);
  private readonly destroyRef = inject(DestroyRef);
  readonly formatEventDateTime = formatEventDateTime;
  readonly formatEventTimeRange = formatEventTimeRange;

  getStatusBadgeClass(status: string | null | undefined): string {
    switch ((status || '').toLowerCase()) {
      case 'published':
      case 'registered':
        return 'pill success';
      case 'cancelled':
        return 'pill danger';
      case 'completed':
        return 'pill info';
      default:
        return 'pill neutral';
    }
  }

  readonly selectedSlug = signal<string | null>(null);
  readonly showCancelModal = signal(false);
  readonly cancelModalError = signal<string | null>(null);
  private lastCancelTrigger: HTMLElement | null = null;
  private documentKeydownListener: ((ev: KeyboardEvent) => void) | null = null;
  @ViewChild('keepRegBtn') keepRegBtn?: ElementRef<HTMLButtonElement>;
  @ViewChild('confirmCancelBtn') confirmCancelBtn?: ElementRef<HTMLButtonElement>;
  readonly searchQuery = signal('');
  readonly typeFilter = signal<EventType | ''>('');
  readonly modeFilter = signal<DeliveryMode | ''>('');

  readonly filteredEvents = computed(() => {
    const q = this.searchQuery().trim().toLowerCase();
    const tp = this.typeFilter();
    const md = this.modeFilter();
    return this.facade.events().filter((ev) => {
      if (q && !ev.title.toLowerCase().includes(q)) return false;
      if (tp && ev.eventType !== tp) return false;
      if (md && ev.deliveryMode !== md) return false;
      return true;
    });
  });

  clearFilters(): void {
    this.searchQuery.set('');
    this.typeFilter.set('');
    this.modeFilter.set('');
  }

  getJoinUrl(detail: {
    status: string;
    meetingUrl: string | null;
    sessions: { id: string; joinUrl: string | null }[];
    myRegistration?: { status: string; eventSessionId: string | null } | null;
  }): string | null {
    if (detail.status !== 'published' || detail.myRegistration?.status !== 'registered') {
      return null;
    }

    const regSessionId = detail.myRegistration.eventSessionId;
    if (regSessionId) {
      const matched = detail.sessions.find((s) => s.id === regSessionId);
      const safeSessionUrl = sanitizeCustomerJoinUrl(matched?.joinUrl);
      if (safeSessionUrl) return safeSessionUrl;
    }

    return sanitizeCustomerJoinUrl(detail.meetingUrl);
  }
  selectedSessionId: string | null = null;
  recordingConsent = false;

  ngOnInit(): void {
    this.destroyRef.onDestroy(() => this.removeCancelKeydownListener());
    this.facade.loadEvents();
  }

  selectEvent(ev: EventListItemDto): void {
    this.selectedSlug.set(ev.slug);
    this.selectedSessionId = null;
    this.recordingConsent = false;
    this.facade.loadEventBySlug(ev.slug);
  }

  onRegister(eventId: string, slug: string, recordingEnabled: boolean): void {
    this.facade.register(
      eventId,
      {
        eventSessionId: this.selectedSessionId,
        recordingConsent: recordingEnabled ? this.recordingConsent : false,
      },
      () => {
        this.facade.loadEventBySlug(slug);
        this.facade.loadEvents();
      }
    );
  }

  openCancelModal(ev?: Event): void {
    this.cancelModalError.set(null);
    this.lastCancelTrigger =
      (ev?.currentTarget as HTMLElement) ??
      (document.activeElement instanceof HTMLElement ? document.activeElement : null);
    this.showCancelModal.set(true);
    this.attachCancelKeydownListener();
    afterNextRender(
      () => {
        if (this.showCancelModal()) {
          this.keepRegBtn?.nativeElement.focus();
        }
      },
      { injector: this.injector }
    );
  }

  closeCancelModal(force = false): void {
    if (!force && this.facade.registrationState().status === 'loading') return;
    this.showCancelModal.set(false);
    this.cancelModalError.set(null);
    this.removeCancelKeydownListener();
    const trigger = this.lastCancelTrigger;
    this.lastCancelTrigger = null;
    if (trigger?.isConnected) {
      if (trigger instanceof HTMLButtonElement && trigger.disabled) {
        afterNextRender(
          () => {
            if (trigger.isConnected && !trigger.disabled) trigger.focus();
          },
          { injector: this.injector }
        );
      } else {
        trigger.focus();
      }
    }
  }

  private attachCancelKeydownListener(): void {
    if (this.documentKeydownListener) return;
    this.documentKeydownListener = (ev: KeyboardEvent) => this.onCancelModalKeydown(ev);
    document.addEventListener('keydown', this.documentKeydownListener);
  }

  private removeCancelKeydownListener(): void {
    if (!this.documentKeydownListener) return;
    document.removeEventListener('keydown', this.documentKeydownListener);
    this.documentKeydownListener = null;
  }

  onCancelModalKeydown(ev: KeyboardEvent): void {
    if (!this.showCancelModal()) return;
    if (ev.key === 'Escape') {
      ev.preventDefault();
      this.closeCancelModal();
      return;
    }
    if (ev.key !== 'Tab') return;

    const focusable = [
      this.keepRegBtn?.nativeElement,
      this.confirmCancelBtn?.nativeElement,
    ].filter((el): el is HTMLButtonElement => !!el && !el.disabled);
    if (focusable.length === 0) {
      ev.preventDefault();
      return;
    }
    const active = document.activeElement as HTMLElement | null;
    const idx = active ? focusable.indexOf(active as HTMLButtonElement) : -1;
    const nextIdx = ev.shiftKey
      ? idx <= 0
        ? focusable.length - 1
        : idx - 1
      : idx === -1 || idx >= focusable.length - 1
        ? 0
        : idx + 1;
    ev.preventDefault();
    focusable[nextIdx].focus();
  }

  onCancel(eventId: string, slug: string): void {
    if (this.facade.registrationState().status === 'loading') return;
    this.cancelModalError.set(null);
    this.facade.cancelRegistration(
      eventId,
      () => {
        this.closeCancelModal(true);
        this.facade.loadEventBySlug(slug);
        this.facade.loadEvents();
      },
      (msg) => {
        this.cancelModalError.set(msg);
        setTimeout(() => {
          if (this.showCancelModal()) this.keepRegBtn?.nativeElement.focus();
        }, 0);
      }
    );
  }
}
