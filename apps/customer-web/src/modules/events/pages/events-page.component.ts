import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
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
        <div class="state-box">Loading events...</div>
      } @else if (facade.listState().status === 'error') {
        <div class="state-box error">{{ facade.listState().error }}</div>
      } @else if (facade.listState().status === 'empty') {
        <div class="state-box">No upcoming events available right now.</div>
      } @else {
        <div class="filters-bar">
          <input
            type="text"
            placeholder="Search events by title..."
            [ngModel]="searchQuery()"
            (ngModelChange)="searchQuery.set($event)"
          />
          <select [ngModel]="typeFilter()" (ngModelChange)="typeFilter.set($event)">
            <option value="">All Types</option>
            <option value="webinar">Webinar</option>
            <option value="live">Live</option>
            <option value="meetup">Meetup</option>
          </select>
          <select [ngModel]="modeFilter()" (ngModelChange)="modeFilter.set($event)">
            <option value="">All Modes</option>
            <option value="online">Online</option>
            <option value="offline">Offline</option>
            <option value="hybrid">Hybrid</option>
          </select>
          @if (searchQuery() || typeFilter() || modeFilter()) {
            <button type="button" class="btn-secondary" (click)="clearFilters()">Clear all</button>
          }
          <span class="result-count">{{ filteredEvents().length }} result(s)</span>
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
                  <span class="pill">{{ ev.eventType }}</span>
                  <span class="pill muted">{{ ev.deliveryMode }}</span>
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
              <div class="state-box">Loading event details...</div>
            } @else if (facade.detailState().status === 'error') {
              <div class="state-box error">{{ facade.detailState().error }}</div>
            } @else if (facade.selectedEvent(); as detail) {
              <div class="detail-card">
                <div class="card-top">
                  <span class="pill">{{ detail.eventType }}</span>
                  <span class="pill muted">{{ detail.deliveryMode }}</span>
                  <span class="pill">{{ detail.status }}</span>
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

                @if (facade.registrationState().status === 'error') {
                  <div class="state-box error">{{ facade.registrationState().error }}</div>
                }

                @if (detail.myRegistration?.status === 'registered') {
                  <div class="reg-box">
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
                      (click)="showCancelModal.set(true)"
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
        <div class="modal-backdrop" role="dialog" aria-modal="true" aria-labelledby="cancel-modal-title">
          <div class="modal-card">
            <h3 id="cancel-modal-title">Cancel Registration?</h3>
            <p class="modal-body">
              You are about to cancel your registration for <strong>{{ detail.title }}</strong>.
              Your seat will be released, and <strong>re-registration is not available</strong> once cancelled.
            </p>
            <div class="modal-actions">
              <button type="button" class="btn-secondary" (click)="showCancelModal.set(false)">
                Keep Registration
              </button>
              <button
                type="button"
                class="btn-danger"
                [disabled]="facade.registrationState().status === 'loading'"
                (click)="onCancel(detail.id, detail.slug); showCancelModal.set(false)"
              >
                Confirm Cancellation
              </button>
            </div>
          </div>
        </div>
      }
    </div>
  `,
  styles: [`
    .events-page { padding: 24px; max-width: 1200px; margin: 0 auto; }
    .page-header { display: flex; justify-content: space-between; align-items: center; margin-bottom: 20px; }
    .page-header h1 { margin: 0; font-size: 22px; }
    .subtitle { margin: 4px 0 0; font-size: 13px; opacity: 0.7; }
    .events-layout { display: grid; grid-template-columns: 1fr; gap: 20px; }
    .filters-bar { display: flex; flex-wrap: wrap; align-items: center; gap: 10px; margin-bottom: 16px; }
    .filters-bar input, .filters-bar select {
      background: var(--surface-card, #141622); color: inherit; border: 1px solid var(--border-subtle, #262a40);
      border-radius: 8px; padding: 8px 12px; font-size: 13px;
    }
    .filters-bar input { flex: 1; min-width: 180px; }
    .result-count { margin-left: auto; font-size: 12px; opacity: 0.7; }
    @media (min-width: 900px) { .events-layout { grid-template-columns: 1fr 1.2fr; } }
    .events-list { display: flex; flex-direction: column; gap: 12px; }
    .event-card { text-align: left; background: var(--surface-card, #141622); border: 1px solid var(--border-subtle, #262a40); border-radius: 10px; padding: 16px; cursor: pointer; color: inherit; }
    .event-card.selected { border-color: #38bdf8; }
    .event-card h3 { margin: 8px 0 4px; font-size: 15px; }
    .card-top { display: flex; align-items: center; gap: 8px; flex-wrap: wrap; }
    .seats { margin-left: auto; font-size: 12px; opacity: 0.8; }
    .meta { font-size: 12px; opacity: 0.7; }
    .detail-card { background: var(--surface-card, #141622); border: 1px solid var(--border-subtle, #262a40); border-radius: 10px; padding: 20px; display: flex; flex-direction: column; gap: 14px; }
    .detail-card h2 { margin: 0; font-size: 18px; }
    .desc { margin: 0; font-size: 13px; opacity: 0.85; line-height: 1.5; }
    .info-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(160px, 1fr)); gap: 12px; font-size: 12px; }
    .lbl { display: block; opacity: 0.6; margin-bottom: 2px; }
    .sessions h4 { margin: 0 0 8px; font-size: 13px; }
    .session-row { display: flex; align-items: center; gap: 10px; padding: 8px; border-radius: 8px; background: rgba(255,255,255,0.03); margin-bottom: 6px; cursor: pointer; }
    .consent-row { display: flex; align-items: center; gap: 8px; font-size: 13px; cursor: pointer; }
    .reg-box { display: flex; align-items: center; justify-content: space-between; gap: 12px; flex-wrap: wrap; padding: 12px; border-radius: 8px; background: rgba(52, 211, 153, 0.1); }
    .reg-info { display: flex; align-items: center; gap: 12px; flex-wrap: wrap; }
    .join-link { text-decoration: none; font-size: 12px; padding: 7px 12px; }
    .state-box { padding: 16px; border-radius: 8px; background: rgba(255,255,255,0.04); font-size: 13px; }
    .state-box.error { background: rgba(244, 63, 94, 0.12); color: #fda4af; }
    .pill { padding: 2px 8px; border-radius: 6px; font-size: 11px; font-weight: 600; background: rgba(56, 189, 248, 0.15); color: #7dd3fc; }
    .pill.muted { background: rgba(255,255,255,0.08); color: inherit; }
    .btn-primary { padding: 10px 16px; border-radius: 8px; border: none; background: #7c5cff; color: #fff; font-weight: 600; cursor: pointer; }
    .btn-primary:disabled { opacity: 0.5; cursor: not-allowed; }
    .btn-secondary { padding: 8px 14px; border-radius: 8px; border: 1px solid var(--border-subtle, #262a40); background: transparent; color: inherit; cursor: pointer; }
    .btn-danger { padding: 8px 14px; border-radius: 8px; border: none; background: #e11d48; color: #fff; font-weight: 600; cursor: pointer; }
    .modal-backdrop { position: fixed; inset: 0; background: rgba(0, 0, 0, 0.7); display: flex; align-items: center; justify-content: center; padding: 16px; z-index: 50; }
    .modal-card { max-width: 420px; width: 100%; background: var(--surface-card, #141622); border: 1px solid var(--border-subtle, #262a40); border-radius: 12px; padding: 20px; }
    .modal-card h3 { margin: 0 0 8px; font-size: 16px; }
    .modal-body { margin: 0 0 18px; font-size: 13px; line-height: 1.5; opacity: 0.85; }
    .modal-actions { display: flex; justify-content: flex-end; gap: 10px; }
  `],
})
export class EventsPageComponent implements OnInit {
  readonly facade = inject(EventsFacade);
  readonly formatEventDateTime = formatEventDateTime;
  readonly formatEventTimeRange = formatEventTimeRange;

  readonly selectedSlug = signal<string | null>(null);
  readonly showCancelModal = signal(false);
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

  onCancel(eventId: string, slug: string): void {
    this.facade.cancelRegistration(eventId, () => {
      this.facade.loadEventBySlug(slug);
      this.facade.loadEvents();
    });
  }
}
