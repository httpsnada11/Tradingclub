import { ChangeDetectionStrategy, Component, ElementRef, OnInit, ViewChild, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AdminEventsFacade } from '../events/admin-events.facade';
import {
  formatEventDateTime,
  formatEventTimeRange,
  formatUtcDateTime,
  resolveEventTimezone,
  utcIsoToZonedDateTimeLocal,
  zonedDateTimeLocalToUtcIso,
} from '../events/event-timezone.util';
import {
  AdminEventListItemDto,
  AdminEventSessionDto,
  AttendanceStatus,
  DeliveryMode,
  EventStatus,
  EventType,
} from '../events/events.types';

@Component({
  selector: 'app-events',
  standalone: true,
  imports: [FormsModule],
  providers: [AdminEventsFacade],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="page">
      <div class="header-row">
        <div>
          <h1>Events Management</h1>
          <p class="subtitle">Create, publish, manage sessions, and track attendee attendance.</p>
        </div>
        <div class="actions">
          <button type="button" class="btn" (click)="openCreate()" [disabled]="facade.mutationLoading()">
            + Create Event
          </button>
          <button type="button" class="btn secondary" (click)="reloadList()" [disabled]="facade.listState().status === 'loading'">
            Refresh
          </button>
        </div>
      </div>

      @if (facade.mutationError()) {
        <div class="alert error">{{ facade.mutationError() }}</div>
      }
      @if (facade.mutationSuccess()) {
        <div class="alert success">{{ facade.mutationSuccess() }}</div>
      }

      <div class="filters">
        <select [(ngModel)]="statusFilter" name="statusFilter">
          <option value="">All Statuses</option>
          <option value="draft">Draft</option>
          <option value="published">Published</option>
          <option value="cancelled">Cancelled</option>
          <option value="completed">Completed</option>
        </select>

        <select [(ngModel)]="typeFilter" name="typeFilter">
          <option value="">All Types</option>
          <option value="webinar">Webinar</option>
          <option value="live">Live</option>
          <option value="meetup">Meetup</option>
        </select>
      </div>

      @if (facade.listState().status === 'loading') {
        <div class="card muted">Loading events...</div>
      } @else if (facade.listState().status === 'error') {
        <div class="card alert error">{{ facade.listState().error }}</div>
      } @else if (filteredEvents().length === 0) {
        <div class="card muted">No events match the current filter.</div>
      } @else {
        <div class="card">
          <table class="table">
            <thead>
              <tr>
                <th>Title</th>
                <th>Type</th>
                <th>Status</th>
                <th>Starts</th>
                <th>Seats</th>
                <th>Actions</th>
              </tr>
            </thead>
            <tbody>
              @for (ev of filteredEvents(); track ev.id) {
                <tr>
                  <td>
                    <strong>{{ ev.title }}</strong>
                    <div class="muted">{{ ev.slug }}</div>
                  </td>
                  <td><span class="badge info">{{ ev.eventType }}</span></td>
                  <td><span class="badge">{{ ev.status }}</span></td>
                  <td>{{ formatEventDateTime(ev.startsAtUtc, ev.timezone, 'short') }}</td>
                  <td>
                    @if (ev.availableSeats === null) {
                      {{ ev.registeredCount }} / Unlimited
                    } @else {
                      {{ ev.registeredCount }} / {{ ev.capacity }} ({{ ev.availableSeats }} left)
                    }
                  </td>
                  <td>
                    <button type="button" class="btn small secondary" (click)="selectEvent(ev)">
                      Manage
                    </button>
                  </td>
                </tr>
              }
            </tbody>
          </table>

          <div class="pager">
            <button type="button" class="btn small secondary" (click)="prevPage()" [disabled]="page() <= 1">
              Prev
            </button>
            <span class="muted">Page {{ page() }}</span>
            <button type="button" class="btn small secondary" (click)="nextPage()" [disabled]="facade.events().length < 20">
              Next
            </button>
          </div>
        </div>
      }

      @if (showForm()) {
        <div class="card" style="margin-top: 20px;">
          <h3>{{ editingId() ? 'Edit Event' : 'Create Event (Draft)' }}</h3>
          <form (ngSubmit)="saveEvent()" class="form-grid">
            <input type="text" placeholder="Title" [ngModel]="formTitle" (ngModelChange)="onTitleChange($event)" name="title" required />
            <input type="text" placeholder="Slug (e.g. london-live-scalping)" [ngModel]="formSlug" (ngModelChange)="onSlugChange($event)" name="slug" required />
            <select [(ngModel)]="formType" name="eventType">
              <option value="webinar">Webinar</option>
              <option value="live">Live</option>
              <option value="meetup">Meetup</option>
            </select>
            <select [(ngModel)]="formDelivery" name="deliveryMode">
              <option value="online">Online</option>
              <option value="offline">Offline</option>
              <option value="hybrid">Hybrid</option>
            </select>
            <label class="field-lbl">Starts ({{ resolveEventTimezone(formTimezone) }})
              <input type="datetime-local" [(ngModel)]="formStartsLocal" name="startsAtLocal" required />
              <span class="utc-preview">UTC: {{ formatUtcPreview(formStartsLocal, formTimezone) }}</span>
            </label>
            <label class="field-lbl">Ends ({{ resolveEventTimezone(formTimezone) }})
              <input type="datetime-local" [(ngModel)]="formEndsLocal" name="endsAtLocal" required />
              <span class="utc-preview">UTC: {{ formatUtcPreview(formEndsLocal, formTimezone) }}</span>
            </label>
            <label class="field-lbl">IANA Timezone
              <select [(ngModel)]="formTimezone" name="timezone" required>
                @for (tz of timezones; track tz) {
                  <option [value]="tz">{{ tz }}</option>
                }
              </select>
            </label>
            <div class="inline-field">
              <label><input type="checkbox" [(ngModel)]="formUnlimited" name="unlimited" /> Unlimited</label>
              @if (!formUnlimited) {
                <input type="number" placeholder="Capacity" [(ngModel)]="formCapacity" name="capacity" min="0" />
              }
            </div>
            <label><input type="checkbox" [(ngModel)]="formRecording" name="recordingEnabled" /> Recording Enabled</label>
            <input type="text" placeholder="Description (optional)" [(ngModel)]="formDescription" name="description" />
            @if (formError()) {
              <div class="alert error" role="alert" style="grid-column: 1 / -1; margin-bottom: 0;">{{ formError() }}</div>
            }
            <div class="actions">
              <button type="submit" class="btn" [disabled]="facade.mutationLoading()">
                {{ facade.mutationLoading() ? 'Saving...' : 'Save' }}
              </button>
              <button type="button" class="btn secondary" (click)="showForm.set(false)">Cancel</button>
            </div>
          </form>
        </div>
      }

      @if (facade.selectedEvent(); as detail) {
        <div class="card" style="margin-top: 20px;">
          <div class="header-row">
            <div>
              <h3>{{ detail.title }} <span class="badge">{{ detail.status }}</span></h3>
              <p class="muted">{{ detail.slug }} · {{ formatEventDateTime(detail.startsAtUtc, detail.timezone, 'medium') }}</p>
            </div>
            <div class="actions">
              <button type="button" class="btn small secondary" (click)="openEdit(detail)" [disabled]="facade.mutationLoading()">Edit</button>
              @if (detail.status === 'draft') {
                <button type="button" class="btn small" (click)="facade.publishEvent(detail.id)" [disabled]="facade.mutationLoading()">Publish</button>
              }
              @if (detail.status === 'published') {
                <button type="button" class="btn small danger" (click)="confirmCancelEvent(detail.id, detail.title, $event)" [disabled]="facade.mutationLoading()">Cancel Event</button>
                <button type="button" class="btn small secondary" (click)="facade.completeEvent(detail.id)" [disabled]="facade.mutationLoading()">Complete</button>
              }
            </div>
          </div>

          <h4 style="margin: 16px 0 8px;">Sessions ({{ detail.sessions.length }})</h4>
          @for (s of detail.sessions; track s.id) {
            <div class="session-block">
              <div class="session-item">
                <span><strong>{{ s.title }}</strong> · {{ formatEventTimeRange(s.startsAtUtc, s.endsAtUtc, detail.timezone) }}</span>
                <div class="actions">
                  <button type="button" class="btn small secondary" (click)="toggleZoom(detail.id, s.id)">
                    {{ expandedZoomSessionId() === s.id ? 'Hide Zoom' : 'Zoom' }}
                  </button>
                  <button type="button" class="btn small secondary" (click)="startEditSession(s)" [disabled]="facade.mutationLoading()">Edit</button>
                  <button type="button" class="btn small danger" (click)="confirmDeleteSession(detail.id, s.id, s.title, $event)" [disabled]="facade.mutationLoading()">Delete</button>
                </div>
              </div>

              @if (expandedZoomSessionId() === s.id) {
                <div class="zoom-panel">
                  @if (facade.zoomStates()[s.id]; as zState) {
                    @if (zState.status === 'loading') {
                      <span class="muted">Loading Zoom status...</span>
                    } @else if (zState.status === 'error') {
                      <div class="zoom-row">
                        <span class="badge danger">Error</span>
                        <span class="muted">{{ zState.error }}</span>
                        <button type="button" class="btn small secondary" (click)="facade.loadZoomMeeting(detail.id, s.id)">Retry</button>
                      </div>
                    } @else if (zState.status === 'empty' || !zState.data) {
                      <div class="zoom-row">
                        <span class="badge">Not linked</span>
                        <button
                          type="button"
                          class="btn small"
                          [disabled]="facade.zoomMutationLoading()[s.id]"
                          (click)="confirmCreateZoom(detail.id, s.id, s.title, $event)"
                        >
                          {{ facade.zoomMutationLoading()[s.id] ? 'Creating...' : 'Create Zoom Meeting' }}
                        </button>
                      </div>
                    } @else {
                      <div class="zoom-details-grid">
                        <div><span class="muted">Linked:</span> {{ zState.data.hasLocalLink ? 'Yes' : 'No' }}</div>
                        <div><span class="muted">Meeting ID:</span> <code>{{ zState.data.zoomMeetingId || '—' }}</code></div>
                        <div><span class="muted">Sync Status:</span> <span class="badge info">{{ zState.data.syncStatus || '—' }}</span></div>
                        <div><span class="muted">Zoom Status:</span> {{ zState.data.zoomStatus || '—' }}</div>
                        <div><span class="muted">Topic:</span> {{ zState.data.topic || '—' }}</div>
                        <div><span class="muted">Start Time:</span> {{ zState.data.startTime || '—' }}</div>
                        <div><span class="muted">Duration:</span> {{ zState.data.duration !== null ? zState.data.duration + ' min' : '—' }}</div>
                        <div><span class="muted">Timezone:</span> {{ zState.data.timezone || '—' }}</div>
                        <div><span class="muted">Last Synced (UTC):</span> {{ zState.data.lastSyncedAtUtc ? formatUtcDateTime(zState.data.lastSyncedAtUtc) : '—' }}</div>
                        <div><span class="muted">Last Error:</span> {{ zState.data.lastSyncErrorCode || '—' }}</div>
                        <div class="actions" style="margin-left: auto;">
                          <button
                            type="button"
                            class="btn small secondary"
                            [disabled]="facade.zoomMutationLoading()[s.id]"
                            (click)="confirmUpdateZoom(detail.id, s.id, s.title, $event)"
                          >
                            Update
                          </button>
                          <button
                            type="button"
                            class="btn small danger"
                            [disabled]="facade.zoomMutationLoading()[s.id]"
                            (click)="confirmDeleteZoom(detail.id, s.id, s.title, $event)"
                          >
                            Delete Zoom
                          </button>
                        </div>
                      </div>
                    }
                  } @else {
                    <span class="muted">Loading Zoom status...</span>
                  }
                </div>
              }
            </div>
          }
          <form (ngSubmit)="saveSession(detail.id)" class="inline-form">
            <input type="text" placeholder="Session title" [(ngModel)]="sessTitle" name="sessTitle" required />
            <input type="text" placeholder="Start UTC" [(ngModel)]="sessStart" name="sessStart" required />
            <input type="text" placeholder="End UTC" [(ngModel)]="sessEnd" name="sessEnd" required />
            <button type="submit" class="btn small" [disabled]="facade.mutationLoading()">
              {{ editingSessionId() ? 'Save Session' : '+ Add Session' }}
            </button>
            @if (editingSessionId()) {
              <button type="button" class="btn small secondary" (click)="cancelEditSession()">Cancel</button>
            }
          </form>

          <h4 style="margin: 20px 0 8px;">Registrations</h4>
          @if (facade.registrationsState().status === 'loading') {
            <div class="muted">Loading registrations...</div>
          } @else if (facade.registrationsState().status === 'empty') {
            <div class="muted">No registrations yet.</div>
          } @else {
            <table class="table">
              <thead>
                <tr>
                  <th>Customer</th>
                  <th>Status</th>
                  <th>Recording Consent (UTC)</th>
                  <th>Attendance</th>
                </tr>
              </thead>
              <tbody>
                @for (r of facade.registrations(); track r.registrationId) {
                  <tr>
                    <td>
                      <strong>{{ r.userFullName }}</strong>
                      <div class="muted">{{ r.userEmail }}</div>
                    </td>
                    <td><span class="badge">{{ r.status }}</span></td>
                    <td>{{ r.recordingConsentAtUtc ? formatUtcDateTime(r.recordingConsentAtUtc) : '—' }}</td>
                    <td>
                      <select
                        [ngModel]="r.attendanceStatus"
                        (ngModelChange)="onAttendanceChange(detail.id, r.registrationId, $event)"
                        [disabled]="facade.mutationLoading()"
                      >
                        <option value="pending">pending</option>
                        <option value="attended">attended</option>
                        <option value="no_show">no_show</option>
                      </select>
                    </td>
                  </tr>
                }
              </tbody>
            </table>
          }
        </div>
      }

      @if (pendingAction(); as action) {
          <div
            class="modal-backdrop"
            role="dialog"
            aria-modal="true"
            aria-labelledby="confirm-modal-title"
            aria-describedby="confirm-modal-desc"
            [attr.aria-busy]="modalBusy()"
            tabindex="-1"
            (keydown)="onModalKeydown($event)"
          >
          <div class="modal-card">
            <h3 id="confirm-modal-title">
              @if (action.type === 'cancel_event') {
                Cancel Event?
              } @else if (action.type === 'create_zoom') {
                Create Zoom Meeting?
              } @else if (action.type === 'update_zoom') {
                Update Zoom Meeting?
              } @else if (action.type === 'delete_zoom') {
                Delete Zoom Meeting?
              } @else {
                Delete Session?
              }
            </h3>
            <p id="confirm-modal-desc" class="modal-body">
              @if (action.type === 'cancel_event') {
                Cancelling <strong>{{ action.label }}</strong> will mark the event as cancelled and
                automatically cancel all active customer registrations.
              } @else if (action.type === 'create_zoom') {
                A new Zoom meeting will be created and linked to session <strong>{{ action.label }}</strong>.
              } @else if (action.type === 'update_zoom') {
                The existing Zoom meeting for <strong>{{ action.label }}</strong> will be updated using the current session schedule.
              } @else if (action.type === 'delete_zoom') {
                Deleting the Zoom meeting for <strong>{{ action.label }}</strong> will unlink and remove it from Zoom.
              } @else {
                Deleting session <strong>{{ action.label }}</strong> will remove it from the event schedule.
              }
            </p>
            @if (modalError()) {
              <div class="alert error modal-error" role="alert">{{ modalError() }}</div>
            }
            <div class="actions" style="justify-content: flex-end; margin-top: 16px;">
              <button #modalCancelBtn type="button" class="btn secondary" [disabled]="modalBusy()" (click)="closeModal()">Cancel</button>
              <button
                #modalPrimaryBtn
                type="button"
                [class]="action.type === 'create_zoom' || action.type === 'update_zoom' ? 'btn' : 'btn danger'"
                [disabled]="modalBusy()"
                (click)="executePendingAction()"
              >
                @if (action.type === 'cancel_event') {
                  {{ modalBusy() ? 'Cancelling...' : 'Confirm Cancel Event' }}
                } @else if (action.type === 'create_zoom') {
                  {{ modalBusy() ? 'Creating...' : 'Confirm Create' }}
                } @else if (action.type === 'update_zoom') {
                  {{ modalBusy() ? 'Updating...' : 'Confirm Update' }}
                } @else {
                  {{ modalBusy() ? 'Deleting...' : 'Confirm Delete' }}
                }
              </button>
            </div>
          </div>
        </div>
      }
    </div>
  `,
  styles: [`
    .header-row { display: flex; justify-content: space-between; align-items: center; gap: 12px; flex-wrap: wrap; }
    .actions { display: flex; gap: 8px; }
    .filters { display: flex; gap: 10px; margin: 14px 0; }
    select, input[type="text"], input[type="number"], input[type="datetime-local"] {
      background: var(--bg-primary); color: var(--text-primary); border: 1px solid var(--border-subtle);
      border-radius: 6px; padding: 7px 10px; font-size: 12px; width: 100%;
    }
    .field-lbl { display: flex; flex-direction: column; gap: 4px; font-size: 11px; color: var(--text-secondary); }
    .utc-preview { font-size: 10px; color: var(--text-secondary); opacity: 0.85; }
    .btn { background: var(--accent); color: #fff; border: none; border-radius: 6px; padding: 8px 14px; font-size: 12px; font-weight: 600; cursor: pointer; }
    .btn.secondary { background: var(--bg-elevated); color: var(--text-primary); border: 1px solid var(--border-subtle); }
    .btn.danger { background: var(--danger); color: #fff; }
    .btn.small { padding: 5px 10px; font-size: 11px; }
    .btn:disabled { opacity: 0.5; cursor: not-allowed; }
    .alert.error { padding: 10px 14px; border-radius: 8px; background: rgba(247, 118, 142, 0.15); color: var(--danger); font-size: 12px; margin-bottom: 12px; }
    .alert.success { padding: 10px 14px; border-radius: 8px; background: rgba(158, 206, 106, 0.15); color: var(--success); font-size: 12px; margin-bottom: 12px; }
    .pager { display: flex; align-items: center; gap: 12px; margin-top: 12px; }
    .form-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(220px, 1fr)); gap: 10px; margin-top: 12px; }
    .inline-field { display: flex; align-items: center; gap: 8px; font-size: 12px; }
    .session-block { border-bottom: 1px solid var(--border-subtle); }
    .session-item { display: flex; justify-content: space-between; align-items: center; padding: 8px 0; font-size: 12px; }
    .zoom-panel { padding: 10px 12px; margin-bottom: 8px; border-radius: 6px; background: var(--bg-primary); border: 1px solid var(--border-subtle); font-size: 12px; }
    .zoom-row { display: flex; align-items: center; gap: 10px; flex-wrap: wrap; }
    .zoom-details-grid { display: flex; align-items: center; gap: 14px; flex-wrap: wrap; }
    button:focus-visible, input:focus-visible, select:focus-visible { outline: 2px solid var(--accent); outline-offset: 2px; }
    .inline-form { display: flex; gap: 8px; flex-wrap: wrap; margin-top: 10px; }
    .modal-backdrop { position: fixed; inset: 0; background: rgba(0, 0, 0, 0.7); display: flex; align-items: center; justify-content: center; padding: 16px; z-index: 50; }
    .modal-card { max-width: 420px; width: 100%; background: var(--bg-surface); border: 1px solid var(--border-subtle); border-radius: 10px; padding: 20px; }
    .modal-card h3 { margin: 0 0 8px; font-size: 16px; }
    .modal-body { margin: 0; font-size: 13px; color: var(--text-secondary); line-height: 1.5; }
    .modal-error { margin-top: 12px; margin-bottom: 0; }
  `],
})
export class EventsComponent implements OnInit {
  readonly facade = inject(AdminEventsFacade);
  readonly formatEventDateTime = formatEventDateTime;
  readonly formatEventTimeRange = formatEventTimeRange;
  readonly formatUtcDateTime = formatUtcDateTime;
  readonly resolveEventTimezone = resolveEventTimezone;

  page = signal(1);
  statusFilter = signal<EventStatus | ''>('');
  typeFilter = signal<EventType | ''>('');
  showForm = signal(false);
  editingId = signal<string | null>(null);
  formError = signal<string | null>(null);
  pendingAction = signal<{ type: 'cancel_event' | 'delete_session' | 'create_zoom' | 'update_zoom' | 'delete_zoom'; eventId: string; sessionId?: string; label: string } | null>(null);
  modalError = signal<string | null>(null);
  readonly modalBusy = computed(() => {
    const action = this.pendingAction();
    if (!action) return false;
    if (action.sessionId && this.facade.zoomMutationLoading()[action.sessionId]) return true;
    return this.facade.mutationLoading();
  });
  expandedZoomSessionId = signal<string | null>(null);
  private lastTriggerEl: HTMLElement | null = null;
  @ViewChild('modalCancelBtn') modalCancelBtn?: ElementRef<HTMLButtonElement>;
  @ViewChild('modalPrimaryBtn') modalPrimaryBtn?: ElementRef<HTMLButtonElement>;

  slugManuallyEdited = false;
  formTitle = '';
  formSlug = '';
  formType: EventType = 'webinar';
  formDelivery: DeliveryMode = 'online';
  formStartsLocal = '2026-12-30T10:00';
  formEndsLocal = '2026-12-31T10:00';
  formTimezone = 'UTC';
  readonly timezones = [
    'UTC',
    'America/New_York',
    'Europe/London',
    'Europe/Berlin',
    'Asia/Dubai',
    'Asia/Kolkata',
    'Asia/Singapore',
    'Asia/Tokyo',
    'Australia/Sydney',
  ];
  formUnlimited = false;
  formCapacity: number | null = 20;
  formRecording = false;
  formDescription = '';

  editingSessionId = signal<string | null>(null);
  private editingSessionSortOrder: number | null = null;
  private editingSessionHostName: string | null = null;
  sessTitle = '';
  sessStart = '';
  sessEnd = '';

  readonly filteredEvents = computed(() => {
    const st = this.statusFilter();
    const tp = this.typeFilter();
    return this.facade.events().filter((e) => (!st || e.status === st) && (!tp || e.eventType === tp));
  });

  ngOnInit(): void {
    this.reloadList();
  }

  reloadList(): void {
    this.facade.loadEvents(this.page(), 20);
  }

  prevPage(): void {
    if (this.page() > 1) {
      this.page.update((p) => p - 1);
      this.reloadList();
    }
  }

  nextPage(): void {
    this.page.update((p) => p + 1);
    this.reloadList();
  }

  selectEvent(ev: AdminEventListItemDto): void {
    this.facade.loadEvent(ev.id);
    this.facade.loadRegistrations(ev.id);
  }

  openCreate(): void {
    this.editingId.set(null);
    this.formError.set(null);
    this.slugManuallyEdited = false;
    this.formTitle = '';
    this.formSlug = '';
    this.showForm.set(true);
  }

  onTitleChange(title: string): void {
    this.formTitle = title;
    if (!this.editingId() && !this.slugManuallyEdited) {
      this.formSlug = title
        .toLowerCase()
        .trim()
        .replace(/[^a-z0-9]+/g, '-')
        .replace(/^-+|-+$/g, '');
    }
  }

  onSlugChange(slug: string): void {
    this.slugManuallyEdited = true;
    this.formSlug = slug;
  }

  openEdit(ev: AdminEventListItemDto): void {
    this.editingId.set(ev.id);
    this.formError.set(null);
    this.formTitle = ev.title;
    this.formSlug = ev.slug;
    this.formType = ev.eventType;
    this.formDelivery = ev.deliveryMode;
    this.formTimezone = ev.timezone;
    this.formStartsLocal = utcIsoToZonedDateTimeLocal(ev.startsAtUtc, ev.timezone);
    this.formEndsLocal = utcIsoToZonedDateTimeLocal(ev.endsAtUtc, ev.timezone);
    this.formUnlimited = ev.capacity === null;
    this.formCapacity = ev.capacity ?? 20;
    this.formRecording = ev.recordingEnabled;
    this.showForm.set(true);
  }

  saveEvent(): void {
    this.formError.set(null);
    const resolvedTz = resolveEventTimezone(this.formTimezone);
    const startsAtUtc = zonedDateTimeLocalToUtcIso(this.formStartsLocal, resolvedTz);
    if (!startsAtUtc) {
      this.formError.set(`Start time is invalid or does not exist in ${resolvedTz}.`);
      return;
    }

    const endsAtUtc = zonedDateTimeLocalToUtcIso(this.formEndsLocal, resolvedTz);
    if (!endsAtUtc) {
      this.formError.set(`End time is invalid or does not exist in ${resolvedTz}.`);
      return;
    }

    const payload = {
      title: this.formTitle,
      slug: this.formSlug,
      description: this.formDescription || null,
      eventType: this.formType,
      deliveryMode: this.formDelivery,
      startsAtUtc,
      endsAtUtc,
      timezone: this.formTimezone,
      capacity: this.formUnlimited ? null : this.formCapacity,
      recordingEnabled: this.formRecording,
    };
    const id = this.editingId();
    if (id) {
      this.facade.updateEvent(id, payload);
    } else {
      this.facade.createEvent(payload, (created) => this.selectEvent(created));
    }
    this.showForm.set(false);
  }

  formatUtcPreview(localValue: string, timezone: string): string {
    const resolvedTz = resolveEventTimezone(timezone);
    const utcIso = zonedDateTimeLocalToUtcIso(localValue, resolvedTz);
    return utcIso ?? `Invalid or skipped DST time in ${resolvedTz}`;
  }

  startEditSession(s: AdminEventSessionDto): void {
    this.editingSessionId.set(s.id);
    this.editingSessionSortOrder = s.sortOrder;
    this.editingSessionHostName = s.hostName;
    this.sessTitle = s.title;
    this.sessStart = s.startsAtUtc;
    this.sessEnd = s.endsAtUtc;
  }

  cancelEditSession(): void {
    this.editingSessionId.set(null);
    this.editingSessionSortOrder = null;
    this.editingSessionHostName = null;
    this.sessTitle = '';
    this.sessStart = '';
    this.sessEnd = '';
  }

  saveSession(eventId: string): void {
    const sid = this.editingSessionId();
    if (sid) {
      this.facade.updateSession(eventId, sid, {
        title: this.sessTitle,
        startsAtUtc: this.sessStart,
        endsAtUtc: this.sessEnd,
        hostName: this.editingSessionHostName,
        sortOrder: this.editingSessionSortOrder ?? 0,
      });
    } else {
      this.facade.createSession(eventId, {
        title: this.sessTitle,
        startsAtUtc: this.sessStart,
        endsAtUtc: this.sessEnd,
        sortOrder: 1,
      });
    }
    this.cancelEditSession();
  }

  onAttendanceChange(eventId: string, registrationId: string, status: AttendanceStatus): void {
    this.facade.updateAttendance(eventId, registrationId, status);
  }

  confirmCancelEvent(eventId: string, title: string, ev?: Event): void {
    this.openModal({ type: 'cancel_event', eventId, label: title }, (ev?.currentTarget as HTMLElement) ?? undefined);
  }

  confirmDeleteSession(eventId: string, sessionId: string, title: string, ev?: Event): void {
    this.openModal({ type: 'delete_session', eventId, sessionId, label: title }, (ev?.currentTarget as HTMLElement) ?? undefined);
  }

  confirmCreateZoom(eventId: string, sessionId: string, title: string, ev: Event): void {
    this.openModal({ type: 'create_zoom', eventId, sessionId, label: title }, ev.currentTarget as HTMLElement);
  }

  confirmUpdateZoom(eventId: string, sessionId: string, title: string, ev: Event): void {
    this.openModal({ type: 'update_zoom', eventId, sessionId, label: title }, ev.currentTarget as HTMLElement);
  }

  confirmDeleteZoom(eventId: string, sessionId: string, title: string, ev: Event): void {
    this.openModal({ type: 'delete_zoom', eventId, sessionId, label: title }, ev.currentTarget as HTMLElement);
  }

  private openModal(
    action: { type: 'cancel_event' | 'delete_session' | 'create_zoom' | 'update_zoom' | 'delete_zoom'; eventId: string; sessionId?: string; label: string },
    trigger?: HTMLElement
  ): void {
    this.modalError.set(null);
    this.lastTriggerEl = trigger ?? (document.activeElement instanceof HTMLElement ? document.activeElement : null);
    this.pendingAction.set(action);
    setTimeout(() => this.modalCancelBtn?.nativeElement.focus(), 0);
  }

  closeModal(force = false): void {
    if (!force && this.modalBusy()) return;
    this.pendingAction.set(null);
    this.modalError.set(null);
    const trigger = this.lastTriggerEl;
    this.lastTriggerEl = null;
    if (trigger?.isConnected) {
      if (trigger instanceof HTMLButtonElement && trigger.disabled) {
        setTimeout(() => {
          if (trigger.isConnected && !trigger.disabled) {
            trigger.focus();
          }
        }, 0);
      } else {
        trigger.focus();
      }
    }
  }

  toggleZoom(eventId: string, sessionId: string): void {
    if (this.expandedZoomSessionId() === sessionId) {
      this.expandedZoomSessionId.set(null);
      return;
    }
    this.expandedZoomSessionId.set(sessionId);
    this.facade.loadZoomMeeting(eventId, sessionId);
  }

  executePendingAction(): void {
    const action = this.pendingAction();
    if (!action || this.modalBusy()) return;
    this.modalError.set(null);
    const callbacks = {
      onSuccess: () => this.closeModal(true),
      onError: (msg: string) => {
        if (!this.pendingAction()) return;
        this.modalError.set(msg);
        setTimeout(() => {
          if (this.pendingAction()) {
            this.modalCancelBtn?.nativeElement.focus();
          }
        }, 0);
      },
    };

    if (action.type === 'cancel_event') {
      this.facade.cancelEvent(action.eventId, callbacks);
    } else if (action.type === 'create_zoom' && action.sessionId) {
      this.facade.createZoomMeeting(action.eventId, action.sessionId, callbacks);
    } else if (action.type === 'update_zoom' && action.sessionId) {
      this.facade.updateZoomMeeting(action.eventId, action.sessionId, callbacks);
    } else if (action.type === 'delete_zoom' && action.sessionId) {
      this.facade.deleteZoomMeeting(action.eventId, action.sessionId, callbacks);
    } else if (action.sessionId) {
      this.facade.deleteSession(action.eventId, action.sessionId, callbacks);
    }
  }

  onModalKeydown(ev: KeyboardEvent): void {
    if (!this.pendingAction()) return;
    if (ev.key === 'Escape') {
      ev.preventDefault();
      this.closeModal();
      return;
    }
    if (ev.key !== 'Tab') return;

    const focusable = [this.modalCancelBtn?.nativeElement, this.modalPrimaryBtn?.nativeElement].filter(
      (el): el is HTMLButtonElement => !!el && !el.disabled
    );
    if (focusable.length === 0) {
      ev.preventDefault();
      return;
    }

    const active = document.activeElement as HTMLElement | null;
    const currentIndex = active ? focusable.indexOf(active as HTMLButtonElement) : -1;
    let nextIndex = currentIndex;
    if (ev.shiftKey) {
      nextIndex = currentIndex <= 0 ? focusable.length - 1 : currentIndex - 1;
    } else {
      nextIndex = currentIndex === -1 || currentIndex >= focusable.length - 1 ? 0 : currentIndex + 1;
    }
    ev.preventDefault();
    focusable[nextIndex].focus();
  }
}
