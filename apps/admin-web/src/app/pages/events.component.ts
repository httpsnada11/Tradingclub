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
  GeneratedSessionDraft,
  MAX_GENERATED_SESSIONS,
  MIN_GENERATED_SESSIONS,
  generateEqualSessions,
  validateSessionDrafts,
} from '../events/session-generator.util';
import {
  AdminEventDetailDto,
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

      @if (showTopMutationError()) {
        <div class="alert error" role="alert">{{ formatFriendlyMessage(facade.mutationError(), facade.selectedEvent()?.sessions) }}</div>
      }
      @if (facade.mutationSuccess()) {
        <div class="alert success" role="status" aria-live="polite">{{ facade.mutationSuccess() }}</div>
      }

      <div class="filters">
        <label class="field-lbl" for="admin-status-filter">Status
          <select id="admin-status-filter" [(ngModel)]="statusFilter" name="statusFilter">
            <option value="">All Statuses</option>
            <option value="draft">Draft</option>
            <option value="published">Published</option>
            <option value="cancelled">Cancelled</option>
            <option value="completed">Completed</option>
          </select>
        </label>

        <label class="field-lbl" for="admin-type-filter">Type
          <select id="admin-type-filter" [(ngModel)]="typeFilter" name="typeFilter">
            <option value="">All Types</option>
            <option value="webinar">Webinar</option>
            <option value="live">Live</option>
            <option value="meetup">Meetup</option>
          </select>
        </label>
      </div>

      @if (facade.listState().status === 'loading') {
        <div class="card muted" role="status" aria-live="polite">Loading events...</div>
      } @else if (facade.listState().status === 'error') {
        <div class="card alert error" role="alert">{{ facade.listState().error }}</div>
      } @else if (filteredEvents().length === 0) {
        <div class="card muted">No events match the current filter.</div>
      } @else {
        <div class="card">
          <div class="table-wrap">
            <table class="table events-table">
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
                    <td><span [class]="getStatusBadgeClass(ev.status)">{{ ev.status }}</span></td>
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
          </div>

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
            <div class="field-wrap">
              <label class="field-lbl" for="event-title">Title
                <input
                  id="event-title"
                  type="text"
                  placeholder="Title"
                  [ngModel]="formTitle"
                  (ngModelChange)="onTitleChange($event)"
                  name="title"
                  [attr.aria-invalid]="hasFieldError(formFieldErrors(), 'title')"
                  required
                />
              </label>
              @if (getFieldError(formFieldErrors(), 'title'); as err) {
                <span class="field-error" role="alert">{{ err }}</span>
              }
            </div>
            <div class="field-wrap">
              <label class="field-lbl" for="event-slug">Slug
                <input
                  id="event-slug"
                  type="text"
                  placeholder="Slug (e.g. london-live-scalping)"
                  [ngModel]="formSlug"
                  (ngModelChange)="onSlugChange($event)"
                  name="slug"
                  [attr.aria-invalid]="hasFieldError(formFieldErrors(), 'slug')"
                  required
                />
              </label>
              @if (getFieldError(formFieldErrors(), 'slug'); as err) {
                <span class="field-error" role="alert">{{ err }}</span>
              }
            </div>
            <label class="field-lbl" for="event-type">Event Type
              <select id="event-type" [(ngModel)]="formType" name="eventType" [attr.aria-invalid]="hasFieldError(formFieldErrors(), 'eventtype')">
                <option value="webinar">Webinar</option>
                <option value="live">Live</option>
                <option value="meetup">Meetup</option>
              </select>
            </label>
            <label class="field-lbl" for="event-delivery">Delivery Mode
              <select id="event-delivery" [(ngModel)]="formDelivery" name="deliveryMode" [attr.aria-invalid]="hasFieldError(formFieldErrors(), 'deliverymode')">
                <option value="online">Online</option>
                <option value="offline">Offline</option>
                <option value="hybrid">Hybrid</option>
              </select>
            </label>
            <label class="field-lbl">Starts ({{ resolveEventTimezone(formTimezone) }})
              <input
                type="datetime-local"
                [(ngModel)]="formStartsLocal"
                name="startsAtLocal"
                [attr.aria-invalid]="hasFieldError(formFieldErrors(), 'startsatutc') || hasFieldError(formFieldErrors(), 'range') || hasFieldError(formFieldErrors(), 'sessions')"
                required
              />
              <span class="utc-preview">UTC: {{ formatUtcPreview(formStartsLocal, formTimezone) }}</span>
              @if (getFieldError(formFieldErrors(), 'startsatutc'); as err) {
                <span class="field-error" role="alert">{{ err }}</span>
              }
            </label>
            <label class="field-lbl">Ends ({{ resolveEventTimezone(formTimezone) }})
              <input
                type="datetime-local"
                [(ngModel)]="formEndsLocal"
                name="endsAtLocal"
                [attr.aria-invalid]="hasFieldError(formFieldErrors(), 'endsatutc') || hasFieldError(formFieldErrors(), 'range') || hasFieldError(formFieldErrors(), 'sessions')"
                required
              />
              <span class="utc-preview">UTC: {{ formatUtcPreview(formEndsLocal, formTimezone) }}</span>
              @if (getFieldError(formFieldErrors(), 'endsatutc') || getFieldError(formFieldErrors(), 'range'); as err) {
                <span class="field-error" role="alert">{{ err }}</span>
              }
            </label>
            <label class="field-lbl">IANA Timezone
              <select [(ngModel)]="formTimezone" name="timezone" [attr.aria-invalid]="hasFieldError(formFieldErrors(), 'timezone')" required>
                @for (tz of timezones; track tz) {
                  <option [value]="tz">{{ tz }}</option>
                }
              </select>
              @if (getFieldError(formFieldErrors(), 'timezone'); as err) {
                <span class="field-error" role="alert">{{ err }}</span>
              }
            </label>
            <div class="inline-field">
              <label class="checkbox-lbl"><input type="checkbox" [(ngModel)]="formUnlimited" name="unlimited" /> Unlimited</label>
              @if (!formUnlimited) {
                <div class="field-wrap" style="flex: 1;">
                  <label class="field-lbl" for="event-capacity">Capacity
                    <input
                      id="event-capacity"
                      type="number"
                      placeholder="Capacity"
                      [(ngModel)]="formCapacity"
                      name="capacity"
                      min="0"
                      [attr.aria-invalid]="hasFieldError(formFieldErrors(), 'capacity')"
                    />
                  </label>
                  @if (getFieldError(formFieldErrors(), 'capacity'); as err) {
                    <span class="field-error" role="alert">{{ err }}</span>
                  }
                </div>
              }
            </div>
            <label class="checkbox-lbl"><input type="checkbox" [(ngModel)]="formRecording" name="recordingEnabled" /> Recording Enabled</label>
            <label class="field-lbl" for="event-description">Description (optional)
              <input id="event-description" type="text" placeholder="Short summary for attendees" [(ngModel)]="formDescription" name="description" />
            </label>
            <label class="field-lbl" for="event-location">Location (optional)
              <input id="event-location" type="text" placeholder="Venue or room (optional)" [(ngModel)]="formLocation" name="location" />
            </label>
            @if (formBannerError()) {
              <div class="alert error" role="alert" style="grid-column: 1 / -1; margin-bottom: 0;">{{ formBannerError() }}</div>
            }
            <div class="actions">
              <button type="submit" class="btn" [disabled]="facade.mutationLoading()">
                {{ facade.mutationLoading() ? 'Saving...' : 'Save' }}
              </button>
              <button type="button" class="btn secondary" [disabled]="facade.mutationLoading()" (click)="cancelEventForm()">Cancel</button>
            </div>
          </form>
        </div>
      }

      @if (facade.selectedEvent(); as detail) {
        <div class="card" style="margin-top: 20px;">
          <div class="header-row">
            <div>
              <h3>
                {{ detail.title }}
                <span [class]="getStatusBadgeClass(detail.status)">{{ detail.status }}</span>
                <span class="badge neutral">{{ detail.deliveryMode }}</span>
              </h3>
              <p class="muted">{{ detail.slug }} · {{ formatEventTimeRange(detail.startsAtUtc, detail.endsAtUtc, detail.timezone) }}</p>
            </div>
            <div class="actions">
              <button type="button" class="btn small secondary" (click)="openEdit(detail)" [disabled]="facade.mutationLoading()">Edit</button>
              @if (detail.status === 'draft') {
                <button type="button" class="btn small" (click)="confirmPublishEvent(detail, $event)" [disabled]="facade.mutationLoading()">Publish</button>
              }
              @if (detail.status === 'published') {
                <button type="button" class="btn small danger" (click)="confirmCancelEvent(detail.id, detail.title, $event)" [disabled]="facade.mutationLoading()">Cancel Event</button>
                <button type="button" class="btn small secondary" (click)="facade.completeEvent(detail.id)" [disabled]="facade.mutationLoading()">Complete</button>
              }
            </div>
          </div>

          <h4 style="margin: 16px 0 8px;">Sessions ({{ detail.sessions.length }})</h4>
          @if (!isZoomSupportedForEvent(detail)) {
            <p class="muted zoom-note">Zoom meetings are not used for offline events.</p>
          } @else if (!canMutateZoom(detail)) {
            <p class="muted zoom-note">{{ getZoomUnavailableReason(detail) }}</p>
          }
          @for (s of detail.sessions; track s.id) {
            <div class="session-block">
              <div class="session-item">
                <span class="session-info"><strong>{{ s.title }}</strong> · {{ formatEventTimeRange(s.startsAtUtc, s.endsAtUtc, detail.timezone) }}</span>
                <div class="actions session-actions">
                  @if (isZoomSupportedForEvent(detail)) {
                    <button
                      type="button"
                      class="btn small secondary"
                      [attr.aria-expanded]="expandedZoomSessionId() === s.id"
                      (click)="toggleZoom(detail.id, s.id)"
                    >
                      {{ expandedZoomSessionId() === s.id ? 'Hide Zoom' : canMutateZoom(detail) ? 'Zoom' : 'View Zoom' }}
                    </button>
                  }
                  <button type="button" class="btn small secondary" (click)="startEditSession(s)" [disabled]="facade.mutationLoading()">Edit</button>
                  <button type="button" class="btn small danger" (click)="confirmDeleteSession(detail.id, s.id, s.title, $event)" [disabled]="facade.mutationLoading()">Delete</button>
                </div>
              </div>

              @if (isZoomSupportedForEvent(detail) && expandedZoomSessionId() === s.id) {
                <div class="zoom-panel">
                  @if (facade.zoomStates()[s.id]; as zState) {
                    @if (zState.status === 'loading') {
                      <span class="muted" role="status" aria-live="polite">Loading Zoom status...</span>
                    } @else if (zState.status === 'error') {
                      <div class="zoom-error-wrap">
                        <div class="alert error zoom-inline-alert" role="alert">
                          <strong>Zoom error:</strong> {{ sanitizeZoomErrorText(zState.error) }}
                        </div>
                        <div class="zoom-row">
                          <span class="badge danger">Failed</span>
                          <button
                            type="button"
                            class="btn small secondary"
                            [disabled]="facade.zoomMutationLoading()[s.id]"
                            (click)="facade.loadZoomMeeting(detail.id, s.id)"
                          >
                            Refresh Status
                          </button>
                          @if (canRetryZoomCreate(detail, zState.data)) {
                            <button
                              type="button"
                              class="btn small"
                              [disabled]="facade.zoomMutationLoading()[s.id]"
                              (click)="confirmCreateZoom(detail.id, s.id, s.title, $event)"
                            >
                              {{ facade.zoomMutationLoading()[s.id] ? 'Creating...' : 'Retry Create Zoom' }}
                            </button>
                          } @else if (canMutateZoom(detail) && zState.data?.hasLocalLink) {
                            <button
                              type="button"
                              class="btn small secondary"
                              [disabled]="facade.zoomMutationLoading()[s.id]"
                              (click)="confirmUpdateZoom(detail.id, s.id, s.title, $event)"
                            >
                              {{ facade.zoomMutationLoading()[s.id] ? 'Updating...' : 'Update' }}
                            </button>
                            <button
                              type="button"
                              class="btn small danger"
                              [disabled]="facade.zoomMutationLoading()[s.id]"
                              (click)="confirmDeleteZoom(detail.id, s.id, s.title, $event)"
                            >
                              {{ facade.zoomMutationLoading()[s.id] ? 'Deleting...' : 'Delete Zoom' }}
                            </button>
                          }
                        </div>
                      </div>
                    } @else if (zState.status === 'empty' || !zState.data) {
                      <div class="zoom-row">
                        <span class="badge neutral">Not created</span>
                        @if (canMutateZoom(detail)) {
                          <button
                            type="button"
                            class="btn small"
                            [disabled]="facade.zoomMutationLoading()[s.id]"
                            (click)="confirmCreateZoom(detail.id, s.id, s.title, $event)"
                          >
                            {{ facade.zoomMutationLoading()[s.id] ? 'Creating...' : 'Create Zoom Meeting' }}
                          </button>
                        } @else {
                          <span class="muted">{{ getZoomUnavailableReason(detail) }}</span>
                        }
                      </div>
                    } @else {
                      @if (zState.data.syncStatus === 'failed' || zState.data.lastSyncErrorCode) {
                        <div class="alert error zoom-inline-alert" role="alert">
                          <strong>Sync failed:</strong>
                          {{ sanitizeZoomErrorText(zState.data.lastSyncErrorCode) || 'The last Zoom synchronization did not complete.' }}
                        </div>
                      }
                      <div class="zoom-details-grid">
                        <div><span class="muted">Linked:</span> {{ zState.data.hasLocalLink ? 'Yes' : 'No' }}</div>
                        <div><span class="muted">Meeting ID:</span> <code>{{ zState.data.zoomMeetingId || '—' }}</code></div>
                        <div><span class="muted">Sync Status:</span> <span [class]="getStatusBadgeClass(zState.data.syncStatus)">{{ getZoomSyncLabel(zState.data) }}</span></div>
                        <div><span class="muted">Zoom Status:</span> {{ zState.data.zoomStatus || '—' }}</div>
                        <div><span class="muted">Topic:</span> {{ zState.data.topic || '—' }}</div>
                        <div><span class="muted">Start Time:</span> {{ zState.data.startTime || '—' }}</div>
                        <div><span class="muted">Duration:</span> {{ zState.data.duration !== null ? zState.data.duration + ' min' : '—' }}</div>
                        <div><span class="muted">Timezone:</span> {{ zState.data.timezone || '—' }}</div>
                        <div><span class="muted">Last Synced (UTC):</span> {{ zState.data.lastSyncedAtUtc ? formatUtcDateTime(zState.data.lastSyncedAtUtc) : '—' }}</div>
                        <div><span class="muted">Last Error:</span> {{ sanitizeZoomErrorText(zState.data.lastSyncErrorCode) || '—' }}</div>
                        <div class="actions zoom-actions">
                          <button
                            type="button"
                            class="btn small secondary"
                            [disabled]="facade.zoomMutationLoading()[s.id]"
                            (click)="facade.loadZoomMeeting(detail.id, s.id)"
                          >
                            Refresh Status
                          </button>
                          @if (canMutateZoom(detail)) {
                            @if (canRetryZoomCreate(detail, zState.data)) {
                              <button
                                type="button"
                                class="btn small"
                                [disabled]="facade.zoomMutationLoading()[s.id]"
                                (click)="confirmCreateZoom(detail.id, s.id, s.title, $event)"
                              >
                                {{ facade.zoomMutationLoading()[s.id] ? 'Creating...' : 'Retry Create Zoom' }}
                              </button>
                            }
                            @if (zState.data.hasLocalLink && zState.data.zoomMeetingId) {
                              <button
                                type="button"
                                class="btn small secondary"
                                [disabled]="facade.zoomMutationLoading()[s.id]"
                                (click)="confirmUpdateZoom(detail.id, s.id, s.title, $event)"
                              >
                                {{ facade.zoomMutationLoading()[s.id] ? 'Updating...' : 'Update' }}
                              </button>
                            }
                            @if (zState.data.hasLocalLink) {
                              <button
                                type="button"
                                class="btn small danger"
                                [disabled]="facade.zoomMutationLoading()[s.id]"
                                (click)="confirmDeleteZoom(detail.id, s.id, s.title, $event)"
                              >
                                {{ facade.zoomMutationLoading()[s.id] ? 'Deleting...' : 'Delete Zoom' }}
                              </button>
                            }
                          }
                        </div>
                      </div>
                      @if (!canMutateZoom(detail)) {
                        <p class="muted zoom-note" style="margin-top: 8px;">{{ getZoomUnavailableReason(detail) }}</p>
                      }
                    }
                  } @else {
                    <span class="muted" role="status" aria-live="polite">Loading Zoom status...</span>
                  }
                </div>
              }
            </div>
          }
          @if (detail.sessions.length === 0) {
            <div class="generator-box">
              <div class="generator-head">
                <div>
                  <strong>Auto Generate Sessions</strong>
                  <div class="muted">
                    Event window: {{ formatEventTimeRange(detail.startsAtUtc, detail.endsAtUtc, detail.timezone) }}
                    @if (generatorTotalMinutes() > 0) {
                      · Total duration: {{ generatorTotalMinutes() }} min
                    }
                  </div>
                </div>
                <div class="generator-controls">
                  <label class="field-lbl" for="gen-session-count">Total Sessions
                    <input
                      id="gen-session-count"
                      type="number"
                      [min]="minGeneratedSessions"
                      [max]="maxGeneratedSessions"
                      [(ngModel)]="generatorCount"
                      name="generatorCount"
                      [disabled]="facade.mutationLoading()"
                    />
                  </label>
                  <button
                    type="button"
                    class="btn small secondary"
                    [disabled]="facade.mutationLoading()"
                    (click)="generateSessionsPreview(detail.startsAtUtc, detail.endsAtUtc)"
                  >
                    Generate Preview
                  </button>
                </div>
              </div>

              @if (generatorError()) {
                <div class="alert error" role="alert" style="margin-top: 10px; margin-bottom: 0;">{{ generatorError() }}</div>
              }

              @if (generatedSessions().length > 0) {
                <div class="generator-preview">
                  <div class="preview-header muted">
                    Preview ({{ generatedSessions().length }} sessions, total {{ generatorTotalMinutes() }} min · displayed in {{ resolveEventTimezone(detail.timezone) }})
                  </div>
                  @for (row of generatedSessions(); track row.sortOrder; let idx = $index) {
                    <div class="preview-row">
                      <span class="badge info">#{{ row.sortOrder }}</span>
                      <input
                        type="text"
                        [(ngModel)]="row.title"
                        [name]="'genTitle' + idx"
                        [attr.aria-label]="'Session ' + (idx + 1) + ' title'"
                        [disabled]="facade.mutationLoading()"
                      />
                      <input
                        type="text"
                        [(ngModel)]="row.startsAtUtc"
                        [name]="'genStart' + idx"
                        [attr.aria-label]="'Session ' + (idx + 1) + ' start UTC'"
                        [disabled]="facade.mutationLoading()"
                      />
                      <input
                        type="text"
                        [(ngModel)]="row.endsAtUtc"
                        [name]="'genEnd' + idx"
                        [attr.aria-label]="'Session ' + (idx + 1) + ' end UTC'"
                        [disabled]="facade.mutationLoading()"
                      />
                      <span class="muted preview-display">
                        {{ formatEventTimeRange(row.startsAtUtc, row.endsAtUtc, detail.timezone) }}
                        ({{ computeDraftMinutes(row.startsAtUtc, row.endsAtUtc) }})
                      </span>
                    </div>
                  }
                  <div class="actions" style="margin-top: 10px;">
                    <button
                      type="button"
                      class="btn small"
                      [disabled]="facade.mutationLoading()"
                      (click)="createGeneratedSessions(detail.id, detail.startsAtUtc, detail.endsAtUtc)"
                    >
                      {{ facade.mutationLoading() ? 'Creating...' : 'Create ' + generatedSessions().length + ' Session(s)' }}
                    </button>
                    <button
                      type="button"
                      class="btn small secondary"
                      [disabled]="facade.mutationLoading()"
                      (click)="clearGeneratedPreview()"
                    >
                      Clear Preview
                    </button>
                  </div>
                </div>
              }
            </div>
          }

          <div class="session-window-hint muted">
            Allowed window: {{ formatEventTimeRange(detail.startsAtUtc, detail.endsAtUtc, detail.timezone) }}
          </div>
          <form (ngSubmit)="saveSession(detail.id)" class="session-form">
            <label class="field-lbl">Session Title
              <input
                type="text"
                placeholder="e.g. Opening Keynote"
                [(ngModel)]="sessTitle"
                name="sessTitle"
                [attr.aria-invalid]="hasFieldError(sessionFieldErrors(), 'title')"
                required
              />
            </label>
            <label class="field-lbl">Starts ({{ resolveEventTimezone(detail.timezone) }})
              <input
                type="datetime-local"
                [(ngModel)]="sessStart"
                name="sessStart"
                [attr.aria-invalid]="hasFieldError(sessionFieldErrors(), 'startsatutc') || hasFieldError(sessionFieldErrors(), 'range')"
                required
              />
              <span class="utc-preview">UTC: {{ formatUtcPreview(sessStart, detail.timezone) }}</span>
            </label>
            <label class="field-lbl">Ends ({{ resolveEventTimezone(detail.timezone) }})
              <input
                type="datetime-local"
                [(ngModel)]="sessEnd"
                name="sessEnd"
                [attr.aria-invalid]="hasFieldError(sessionFieldErrors(), 'endsatutc') || hasFieldError(sessionFieldErrors(), 'range')"
                required
              />
              <span class="utc-preview">UTC: {{ formatUtcPreview(sessEnd, detail.timezone) }}</span>
            </label>
            <div class="session-form-actions">
              <button type="submit" class="btn small" [disabled]="facade.mutationLoading()">
                @if (facade.mutationLoading()) {
                  {{ editingSessionId() ? 'Saving...' : 'Adding...' }}
                } @else {
                  {{ editingSessionId() ? 'Save Session' : '+ Add Session' }}
                }
              </button>
              @if (editingSessionId()) {
                <button type="button" class="btn small secondary" [disabled]="facade.mutationLoading()" (click)="cancelEditSession()">Cancel</button>
              }
            </div>
          </form>
          @if (sessionError()) {
            <div class="alert error session-form-error" role="alert">{{ formatFriendlyMessage(sessionError(), detail.sessions) }}</div>
          }

          <h4 style="margin: 20px 0 8px;">Registrations</h4>
          @if (facade.registrationsState().status === 'loading') {
            <div class="muted">Loading registrations...</div>
          } @else if (facade.registrationsState().status === 'empty') {
            <div class="muted">No registrations yet.</div>
          } @else {
            <div class="table-wrap">
              <table class="table registrations-table">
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
                      <td><span [class]="getStatusBadgeClass(r.status)">{{ r.status }}</span></td>
                      <td>{{ r.recordingConsentAtUtc ? formatUtcDateTime(r.recordingConsentAtUtc) : '—' }}</td>
                      <td>
                        <select
                          [ngModel]="r.attendanceStatus"
                          (ngModelChange)="onAttendanceChange(detail.id, r.registrationId, $event)"
                          [attr.aria-label]="'Attendance status for ' + r.userFullName"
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
            </div>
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
              @if (action.type === 'publish_event') {
                Publish Event?
              } @else if (action.type === 'cancel_event') {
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
            <div id="confirm-modal-desc" class="modal-body">
              @if (action.type === 'publish_event') {
                <p style="margin: 0 0 8px;">
                  You are about to publish <strong>{{ action.label }}</strong>.
                </p>
                @if (action.schedule) {
                  <p class="modal-meta"><strong>Schedule:</strong> {{ action.schedule }}</p>
                }
                @if (action.meta) {
                  <p class="modal-meta">{{ action.meta }}</p>
                }
                <p style="margin: 8px 0 0;">
                  Publishing makes this event visible to customers and allows registrations.
                </p>
                @if (action.deliveryMode === 'offline') {
                  <p class="modal-meta" style="margin-top: 6px;">Zoom meetings are not required for offline events.</p>
                } @else {
                  <p class="modal-meta" style="margin-top: 6px;">All sessions must have a synced Zoom meeting linked before publishing.</p>
                }
              } @else if (action.type === 'cancel_event') {
                <p style="margin: 0;">
                  Cancelling <strong>{{ action.label }}</strong> will mark the event as cancelled and
                  automatically cancel all active customer registrations.
                </p>
              } @else if (action.type === 'create_zoom') {
                <p style="margin: 0;">
                  A Zoom meeting will be created and linked to session <strong>{{ action.label }}</strong>.
                </p>
              } @else if (action.type === 'update_zoom') {
                <p style="margin: 0;">
                  The existing Zoom meeting for <strong>{{ action.label }}</strong> will be updated using the current session schedule.
                </p>
              } @else if (action.type === 'delete_zoom') {
                <p style="margin: 0;">
                  Deleting the Zoom meeting for <strong>{{ action.label }}</strong> will unlink and remove it from Zoom.
                </p>
              } @else {
                <p style="margin: 0;">
                  Deleting session <strong>{{ action.label }}</strong> will remove it from the event schedule.
                </p>
              }
            </div>
            @if (modalError()) {
              <div class="alert error modal-error" role="alert">{{ sanitizeZoomErrorText(formatFriendlyMessage(modalError(), facade.selectedEvent()?.sessions)) }}</div>
            }
            <div class="actions" style="justify-content: flex-end; margin-top: 16px;">
              <button #modalCancelBtn type="button" class="btn secondary" [disabled]="modalBusy()" (click)="closeModal()">Cancel</button>
              <button
                #modalPrimaryBtn
                type="button"
                [class]="action.type === 'publish_event' || action.type === 'create_zoom' || action.type === 'update_zoom' ? 'btn' : 'btn danger'"
                [disabled]="modalBusy()"
                (click)="executePendingAction()"
              >
                @if (action.type === 'publish_event') {
                  {{ modalBusy() ? 'Publishing...' : 'Confirm Publish' }}
                } @else if (action.type === 'cancel_event') {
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
    .page { min-width: 0; overflow-wrap: anywhere; }
    .page h1, .page h3, .page h4, .subtitle { overflow-wrap: anywhere; }
    .page .muted, .subtitle { color: var(--text-secondary); }
    .header-row { display: flex; justify-content: space-between; align-items: center; gap: 12px; flex-wrap: wrap; }
    .header-row > div:first-child { min-width: 0; flex: 1 1 220px; }
    .actions { display: flex; gap: 8px; flex-wrap: wrap; align-items: center; }
    .filters { display: flex; gap: 10px; margin: 14px 0; flex-wrap: wrap; }
    .events-table { min-width: 660px; }
    .registrations-table { min-width: 560px; }
    .events-table th, .registrations-table th { color: var(--text-secondary); }
    .events-table th, .registrations-table th,
    .events-table td:not(:first-child), .registrations-table td:not(:first-child) { white-space: nowrap; }
    .events-table td:first-child, .registrations-table td:first-child { min-width: 170px; overflow-wrap: anywhere; }
    select, input[type="text"], input[type="number"], input[type="datetime-local"] {
      background: var(--bg-primary); color: var(--text-primary); border: 1px solid var(--border-subtle);
      border-radius: 6px; padding: 7px 10px; font-size: 12px; width: 100%; max-width: 100%; min-width: 0;
    }
    select:hover:not(:disabled), input:hover:not(:disabled) { border-color: var(--text-secondary); }
    input::placeholder { color: var(--text-secondary); opacity: 0.78; }
    .field-lbl { display: flex; flex-direction: column; gap: 4px; font-size: 11px; color: var(--text-secondary); min-width: 0; }
    .field-wrap { display: flex; flex-direction: column; gap: 4px; min-width: 0; }
    .field-error { font-size: 11px; color: var(--danger); }
    [aria-invalid="true"] { border-color: var(--danger) !important; }
    .session-form-error { margin-top: 8px; margin-bottom: 0; }
    .utc-preview { font-size: 11px; color: var(--text-secondary); }
    .page .badge { display: inline-flex; align-items: center; padding: 2px 8px; border-radius: 6px; font-size: 11px; font-weight: 600; white-space: nowrap; border: 1px solid var(--border-subtle); color: var(--text-secondary); background: color-mix(in srgb, var(--text-secondary) 12%, transparent); }
    .page .badge.success { color: var(--success); border-color: color-mix(in srgb, var(--success) 40%, transparent); background: color-mix(in srgb, var(--success) 12%, transparent); }
    .page .badge.warning { color: var(--warning); border-color: color-mix(in srgb, var(--warning) 40%, transparent); background: color-mix(in srgb, var(--warning) 12%, transparent); }
    .page .badge.danger { color: var(--danger); border-color: color-mix(in srgb, var(--danger) 35%, transparent); background: color-mix(in srgb, var(--danger) 10%, transparent); }
    .page .badge.info { color: var(--info); border-color: color-mix(in srgb, var(--info) 40%, transparent); background: color-mix(in srgb, var(--info) 12%, transparent); }
    .page .badge.neutral { color: var(--text-secondary); border-color: color-mix(in srgb, var(--text-secondary) 35%, transparent); background: color-mix(in srgb, var(--text-secondary) 12%, transparent); }
    .btn { background: var(--accent); color: var(--bg-primary); border: 1px solid transparent; border-radius: 6px; padding: 8px 14px; font-size: 12px; font-weight: 600; cursor: pointer; white-space: nowrap; }
    .btn:hover:not(:disabled) { background: var(--accent-hover); }
    .btn.secondary { background: var(--bg-elevated); color: var(--text-primary); border: 1px solid var(--border-subtle); }
    .btn.secondary:hover:not(:disabled) { background: var(--bg-surface); border-color: var(--accent); }
    .btn.danger { background: var(--danger); color: var(--bg-primary); }
    .btn.danger:hover:not(:disabled) { filter: brightness(1.06); }
    .btn.small { padding: 5px 10px; font-size: 11px; }
    .btn:disabled { opacity: 0.55; cursor: not-allowed; }
    .alert.error { padding: 10px 14px; border-radius: 8px; background: color-mix(in srgb, var(--danger) 10%, transparent); border: 1px solid color-mix(in srgb, var(--danger) 35%, transparent); color: var(--danger); font-size: 12px; margin-bottom: 12px; overflow-wrap: anywhere; }
    .alert.success { padding: 10px 14px; border-radius: 8px; background: color-mix(in srgb, var(--success) 12%, transparent); border: 1px solid color-mix(in srgb, var(--success) 40%, transparent); color: var(--success); font-size: 12px; margin-bottom: 12px; overflow-wrap: anywhere; }
    .pager { display: flex; align-items: center; gap: 12px; margin-top: 12px; flex-wrap: wrap; }
    .form-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(220px, 100%), 1fr)); gap: 10px; margin-top: 12px; }
    .form-grid .actions { grid-column: 1 / -1; }
    .inline-field { display: flex; align-items: center; gap: 10px; font-size: 12px; flex-wrap: wrap; min-width: 0; }
    .checkbox-lbl { display: inline-flex; align-items: center; gap: 6px; font-size: 12px; white-space: nowrap; cursor: pointer; min-height: 36px; }
    .checkbox-lbl input[type="checkbox"] { width: 16px; height: 16px; margin: 0; flex-shrink: 0; }
    .session-block { border-bottom: 1px solid var(--border-subtle); }
    .session-item { display: flex; justify-content: space-between; align-items: center; gap: 10px; flex-wrap: wrap; padding: 8px 0; font-size: 12px; }
    .session-info { min-width: 0; flex: 1 1 200px; overflow-wrap: anywhere; }
    .session-actions { flex-shrink: 0; }
    .zoom-panel { padding: 10px 12px; margin-bottom: 8px; border-radius: 8px; background: var(--bg-primary); border: 1px solid var(--border-subtle); font-size: 12px; overflow-wrap: anywhere; }
    .zoom-note { font-size: 12px; margin: 0 0 8px; }
    .zoom-inline-alert { margin-bottom: 8px; padding: 8px 12px; }
    .zoom-error-wrap { display: flex; flex-direction: column; gap: 4px; }
    .modal-meta { font-size: 12px; color: var(--text-secondary); margin: 0 0 4px; }
    .zoom-row { display: flex; align-items: center; gap: 10px; flex-wrap: wrap; }
    .zoom-details-grid { display: flex; align-items: center; gap: 14px; flex-wrap: wrap; }
    .zoom-actions { margin-left: auto; }
    button:focus-visible, input:focus-visible, select:focus-visible { outline: 2px solid var(--accent); outline-offset: 2px; }
    .session-window-hint { font-size: 11px; margin-top: 12px; overflow-wrap: anywhere; }
    .session-form { display: grid; grid-template-columns: minmax(160px, 1.2fr) minmax(200px, 1fr) minmax(200px, 1fr) auto; gap: 10px; align-items: start; margin-top: 6px; }
    .session-form-actions { display: flex; gap: 8px; padding-top: 19px; flex-wrap: wrap; }
    @media (max-width: 960px) { .session-form { grid-template-columns: 1fr 1fr; } .session-form-actions { padding-top: 0; grid-column: 1 / -1; } }
    @media (max-width: 600px) {
      .header-row { align-items: flex-start; }
      .filters .field-lbl { flex: 1 1 140px; }
      .session-form { grid-template-columns: 1fr; }
      .session-item { align-items: flex-start; }
      .zoom-actions { margin-left: 0; width: 100%; }
      .generator-controls { width: 100%; flex-wrap: wrap; }
      .generator-controls .field-lbl { flex: 1 1 120px; }
      .generator-controls input { width: 100%; }
    }
    @media (max-width: 768px) {
      .btn, .btn.small { min-height: 40px; }
      .filters select, .form-grid input, .form-grid select, .session-form input, .registrations-table select { min-height: 40px; }
    }
    .inline-form { display: flex; gap: 8px; flex-wrap: wrap; margin-top: 10px; }
    .generator-box { padding: 12px; margin: 10px 0 12px; border-radius: 8px; background: var(--bg-primary); border: 1px solid var(--border-subtle); font-size: 12px; overflow-wrap: anywhere; }
    .generator-head { display: flex; justify-content: space-between; align-items: flex-end; gap: 12px; flex-wrap: wrap; }
    .generator-controls { display: flex; align-items: flex-end; gap: 8px; flex-wrap: wrap; }
    .generator-controls input { width: 96px; }
    .generator-preview { margin-top: 12px; display: flex; flex-direction: column; gap: 8px; }
    .preview-header { font-size: 11px; }
    .preview-row { display: grid; grid-template-columns: auto minmax(120px, 1fr) minmax(165px, 1fr) minmax(165px, 1fr) minmax(180px, 1.3fr); gap: 8px; align-items: center; }
    .preview-display { font-size: 11px; }
    @media (max-width: 960px) { .preview-row { grid-template-columns: 1fr; } }
    .modal-backdrop { position: fixed; inset: 0; background: color-mix(in srgb, var(--bg-primary) 78%, transparent); display: flex; align-items: center; justify-content: center; padding: 16px; z-index: 50; }
    .modal-card { max-width: 420px; width: 100%; max-height: calc(100vh - 32px); overflow-y: auto; background: var(--bg-surface); border: 1px solid var(--border-subtle); border-radius: 12px; padding: 20px; }
    .modal-card h3 { margin: 0 0 8px; font-size: 16px; }
    .modal-body { margin: 0; font-size: 13px; color: var(--text-secondary); line-height: 1.5; overflow-wrap: anywhere; }
    .modal-error { margin-top: 12px; margin-bottom: 0; }
  `],
})
export class EventsComponent implements OnInit {
  readonly facade = inject(AdminEventsFacade);
  readonly formatEventDateTime = formatEventDateTime;
  readonly formatEventTimeRange = formatEventTimeRange;
  readonly formatUtcDateTime = formatUtcDateTime;
  readonly resolveEventTimezone = resolveEventTimezone;

  getStatusBadgeClass(status: string | null | undefined): string {
    switch ((status || '').toLowerCase()) {
      case 'published':
      case 'registered':
      case 'attended':
      case 'synced':
        return 'badge success';
      case 'cancelled':
      case 'failed':
      case 'no_show':
      case 'not_found':
        return 'badge danger';
      case 'completed':
        return 'badge info';
      case 'syncing':
      case 'pending':
      case 'remote_create_requested':
        return 'badge warning';
      default:
        return 'badge neutral';
    }
  }

  isZoomSupportedForEvent(detail: AdminEventDetailDto): boolean {
    return detail.deliveryMode !== 'offline';
  }

  canMutateZoom(detail: AdminEventDetailDto): boolean {
    return detail.deliveryMode !== 'offline' && detail.status !== 'cancelled' && detail.status !== 'completed';
  }

  getZoomUnavailableReason(detail: AdminEventDetailDto): string | null {
    if (detail.deliveryMode === 'offline') {
      return 'Zoom meetings are not used for offline events.';
    }
    if (detail.status === 'cancelled') {
      return 'Zoom actions are unavailable because this event is cancelled. Existing Zoom details are shown read-only.';
    }
    if (detail.status === 'completed') {
      return 'Zoom actions are unavailable because this event is completed. Existing Zoom details are shown read-only.';
    }
    return null;
  }

  getZoomSyncLabel(data: AdminEventDetailDto['sessions'] extends unknown ? { hasLocalLink: boolean; syncStatus: string | null | undefined } : never): string {
    const st = (data.syncStatus || '').toLowerCase();
    if (st === 'synced') return 'Synced';
    if (st === 'failed') return 'Failed';
    if (st === 'syncing') return 'Syncing';
    if (st === 'not_found') return 'Not found';
    if (!data.hasLocalLink) return 'Not created';
    return 'Not synced';
  }

  canRetryZoomCreate(
    detail: AdminEventDetailDto,
    data: { hasLocalLink: boolean; zoomMeetingId: string | null; syncStatus: string | null | undefined } | null | undefined
  ): boolean {
    if (!this.canMutateZoom(detail)) return false;
    if (!data) return true;
    return !data.zoomMeetingId && (!data.hasLocalLink || data.syncStatus === 'failed' || data.syncStatus === 'not_synced');
  }

  sanitizeZoomErrorText(message: string | null | undefined): string {
    if (!message) return '';
    return message
      .replace(/Bearer\s+[A-Za-z0-9._-]+/gi, 'Bearer [redacted]')
      .replace(/(password|secret|token|zak|start_url)\s*[=:]\s*[^\s;,&]+/gi, '$1=[redacted]');
  }

  page = signal(1);
  statusFilter = signal<EventStatus | ''>('');
  typeFilter = signal<EventType | ''>('');
  showForm = signal(false);
  editingId = signal<string | null>(null);
  formError = signal<string | null>(null);
  formFieldErrors = signal<Record<string, string[]>>({});
  sessionError = signal<string | null>(null);
  sessionFieldErrors = signal<Record<string, string[]>>({});
  pendingAction = signal<{
    type: 'publish_event' | 'cancel_event' | 'delete_session' | 'create_zoom' | 'update_zoom' | 'delete_zoom';
    eventId: string;
    sessionId?: string;
    label: string;
    schedule?: string;
    meta?: string;
    deliveryMode?: DeliveryMode;
  } | null>(null);
  modalError = signal<string | null>(null);
  readonly modalBusy = computed(() => {
    const action = this.pendingAction();
    if (!action) return false;
    if (action.sessionId && this.facade.zoomMutationLoading()[action.sessionId]) return true;
    return this.facade.mutationLoading();
  });
  private readonly inlineEventErrorKeys = new Set([
    'title',
    'slug',
    'eventtype',
    'deliverymode',
    'startsatutc',
    'endsatutc',
    'range',
    'timezone',
    'capacity',
  ]);
  readonly formBannerError = computed(() => {
    const err = this.formError();
    if (!err) return null;
    const fields = this.formFieldErrors();
    const keys = Object.keys(fields);
    if (keys.length > 0 && keys.every((k) => this.inlineEventErrorKeys.has(k.toLowerCase()))) {
      return null;
    }
    return this.formatFriendlyMessage(err, this.facade.selectedEvent()?.sessions);
  });
  readonly showTopMutationError = computed(() => {
    const err = this.facade.mutationError();
    if (!err) return false;
    if (this.pendingAction() && this.modalError()) return false;
    if (this.showForm() && this.formError()) return false;
    if (this.sessionError()) return false;
    if (this.generatorError()) return false;
    const expandedId = this.expandedZoomSessionId();
    if (expandedId) {
      const zState = this.facade.zoomStates()[expandedId];
      if (zState?.status === 'error' && zState.error === err) return false;
    }
    return true;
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
  formLocation = '';
  private editingMeetingUrl: string | null = null;
  private editingZoomMeetingId: string | null = null;

  editingSessionId = signal<string | null>(null);
  private editingSessionSortOrder: number | null = null;
  private editingSessionHostName: string | null = null;
  sessTitle = '';
  sessStart = '';
  sessEnd = '';

  readonly minGeneratedSessions = MIN_GENERATED_SESSIONS;
  readonly maxGeneratedSessions = MAX_GENERATED_SESSIONS;
  generatorCount = 3;
  generatedSessions = signal<GeneratedSessionDraft[]>([]);
  generatorTotalMinutes = signal(0);
  generatorError = signal<string | null>(null);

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
    this.clearGeneratedPreview();
    this.cancelEditSession();
    this.expandedZoomSessionId.set(null);
    this.facade.loadEvent(ev.id);
    this.facade.loadRegistrations(ev.id);
  }

  generateSessionsPreview(eventStartsAtUtc: string, eventEndsAtUtc: string): void {
    this.generatorError.set(null);
    const result = generateEqualSessions(eventStartsAtUtc, eventEndsAtUtc, this.generatorCount);
    this.generatorTotalMinutes.set(result.totalMinutes);
    if (result.error) {
      this.generatedSessions.set([]);
      this.generatorError.set(result.error);
      return;
    }
    this.generatedSessions.set(result.sessions);
  }

  clearGeneratedPreview(): void {
    this.generatedSessions.set([]);
    this.generatorTotalMinutes.set(0);
    this.generatorError.set(null);
  }

  createGeneratedSessions(eventId: string, eventStartsAtUtc: string, eventEndsAtUtc: string): void {
    if (this.facade.mutationLoading()) return;
    const drafts = this.generatedSessions();
    const validationError = validateSessionDrafts(drafts, eventStartsAtUtc, eventEndsAtUtc);
    if (validationError) {
      this.generatorError.set(validationError);
      return;
    }

    this.generatorError.set(null);
    const payload = drafts.map((d, idx) => ({
      title: d.title.trim(),
      startsAtUtc: d.startsAtUtc.trim(),
      endsAtUtc: d.endsAtUtc.trim(),
      sortOrder: idx + 1,
    }));
    this.facade.bulkCreateSessions(eventId, payload, {
      onSuccess: () => this.clearGeneratedPreview(),
      onError: (msg) => this.generatorError.set(msg),
    });
  }

  computeDraftMinutes(startsAtUtc: string, endsAtUtc: string): string {
    const startMs = Date.parse(startsAtUtc);
    const endMs = Date.parse(endsAtUtc);
    if (Number.isNaN(startMs) || Number.isNaN(endMs) || endMs <= startMs) {
      return 'invalid';
    }
    const mins = Math.round((endMs - startMs) / 60_000);
    return `${mins} min`;
  }

  openCreate(): void {
    this.editingId.set(null);
    this.formError.set(null);
    this.formFieldErrors.set({});
    this.slugManuallyEdited = false;
    this.formTitle = '';
    this.formSlug = '';
    this.formDescription = '';
    this.formLocation = '';
    this.editingMeetingUrl = null;
    this.editingZoomMeetingId = null;
    this.showForm.set(true);
  }

  cancelEventForm(): void {
    if (this.facade.mutationLoading()) return;
    this.showForm.set(false);
    this.formError.set(null);
    this.formFieldErrors.set({});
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

  private isEventDetail(ev: AdminEventListItemDto | AdminEventDetailDto): ev is AdminEventDetailDto {
    return 'description' in ev && 'location' in ev && 'meetingUrl' in ev && 'zoomMeetingId' in ev;
  }

  openEdit(ev: AdminEventListItemDto | AdminEventDetailDto): void {
    if (this.isEventDetail(ev)) {
      this.populateEditForm(ev);
      return;
    }
    this.facade.loadEvent(ev.id, (detail) => this.populateEditForm(detail));
  }

  private populateEditForm(ev: AdminEventDetailDto): void {
    this.editingId.set(ev.id);
    this.formError.set(null);
    this.formFieldErrors.set({});
    this.formTitle = ev.title;
    this.formSlug = ev.slug;
    this.formDescription = ev.description ?? '';
    this.formLocation = ev.location ?? '';
    this.editingMeetingUrl = ev.meetingUrl ?? null;
    this.editingZoomMeetingId = ev.zoomMeetingId ?? null;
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
    if (this.facade.mutationLoading()) return;
    this.formError.set(null);
    this.formFieldErrors.set({});
    const resolvedTz = resolveEventTimezone(this.formTimezone);
    const startsAtUtc = zonedDateTimeLocalToUtcIso(this.formStartsLocal, resolvedTz);
    if (!startsAtUtc) {
      this.formError.set(`Start time is invalid or does not exist in ${resolvedTz}.`);
      this.formFieldErrors.set({ startsatutc: [`Start time is invalid or does not exist in ${resolvedTz}.`] });
      return;
    }

    const endsAtUtc = zonedDateTimeLocalToUtcIso(this.formEndsLocal, resolvedTz);
    if (!endsAtUtc) {
      this.formError.set(`End time is invalid or does not exist in ${resolvedTz}.`);
      this.formFieldErrors.set({ endsatutc: [`End time is invalid or does not exist in ${resolvedTz}.`] });
      return;
    }

    const id = this.editingId();
    const payload = {
      title: this.formTitle,
      slug: this.formSlug,
      description: this.formDescription || null,
      location: this.formLocation.trim() || null,
      meetingUrl: id ? this.editingMeetingUrl : null,
      zoomMeetingId: id ? this.editingZoomMeetingId : null,
      eventType: this.formType,
      deliveryMode: this.formDelivery,
      startsAtUtc,
      endsAtUtc,
      timezone: this.formTimezone,
      capacity: this.formUnlimited ? null : this.formCapacity,
      recordingEnabled: this.formRecording,
    };
    const onError = (msg: string, fieldErrors?: Record<string, string[]>) => {
      this.formError.set(msg);
      this.formFieldErrors.set(fieldErrors ?? {});
    };
    if (id) {
      this.facade.updateEvent(id, payload, {
        onSuccess: () => {
          this.formError.set(null);
          this.formFieldErrors.set({});
          this.showForm.set(false);
        },
        onError,
      });
    } else {
      this.facade.createEvent(
        payload,
        (created) => {
          this.formError.set(null);
          this.formFieldErrors.set({});
          this.showForm.set(false);
          this.selectEvent(created);
        },
        onError
      );
    }
  }

  hasFieldError(errors: Record<string, string[]>, key: string): boolean {
    return !!errors[key.toLowerCase()]?.length;
  }

  getFieldError(errors: Record<string, string[]>, key: string): string | null {
    const msgs = errors[key.toLowerCase()];
    return msgs && msgs.length > 0 ? msgs.join(' ') : null;
  }

  formatFriendlyMessage(message: string | null | undefined, sessions?: AdminEventSessionDto[]): string {
    if (!message) return '';
    const byId = new Map((sessions ?? []).map((s) => [s.id.toLowerCase(), s.title?.trim()]));
    const withNamedSessions = message.replace(
      /Session\s+'([^']*?)\s*\(([0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12})\)'/gi,
      (_, title: string, id: string) => {
        const cleanTitle = title.trim() || byId.get(id.toLowerCase()) || 'Untitled session';
        return `Session '${cleanTitle}'`;
      }
    );
    return withNamedSessions.replace(
      /\s*\([0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}\)/gi,
      ''
    );
  }

  formatUtcPreview(localValue: string, timezone: string): string {
    if (!localValue?.trim()) return '—';
    const resolvedTz = resolveEventTimezone(timezone);
    const utcIso = zonedDateTimeLocalToUtcIso(localValue, resolvedTz);
    return utcIso ?? `Invalid or skipped DST time in ${resolvedTz}`;
  }

  startEditSession(s: AdminEventSessionDto, eventTimezone?: string): void {
    const resolvedTz = resolveEventTimezone(eventTimezone ?? this.facade.selectedEvent()?.timezone);
    this.editingSessionId.set(s.id);
    this.editingSessionSortOrder = s.sortOrder;
    this.editingSessionHostName = s.hostName;
    this.sessionError.set(null);
    this.sessionFieldErrors.set({});
    this.sessTitle = s.title;
    this.sessStart = utcIsoToZonedDateTimeLocal(s.startsAtUtc, resolvedTz);
    this.sessEnd = utcIsoToZonedDateTimeLocal(s.endsAtUtc, resolvedTz);
  }

  cancelEditSession(): void {
    this.editingSessionId.set(null);
    this.editingSessionSortOrder = null;
    this.editingSessionHostName = null;
    this.sessionError.set(null);
    this.sessionFieldErrors.set({});
    this.sessTitle = '';
    this.sessStart = '';
    this.sessEnd = '';
  }

  saveSession(eventId: string): void {
    if (this.facade.mutationLoading()) return;
    this.sessionError.set(null);
    this.sessionFieldErrors.set({});

    const title = this.sessTitle.trim();
    if (!title) {
      const msg = 'Session title is required.';
      this.sessionError.set(msg);
      this.sessionFieldErrors.set({ title: [msg] });
      return;
    }

    const detail = this.facade.selectedEvent();
    const resolvedTz = resolveEventTimezone(detail?.timezone);
    const startsAtUtc = zonedDateTimeLocalToUtcIso(this.sessStart, resolvedTz);
    if (!startsAtUtc) {
      const msg = `Start time is invalid or does not exist in ${resolvedTz}.`;
      this.sessionError.set(msg);
      this.sessionFieldErrors.set({ startsatutc: [msg] });
      return;
    }

    const endsAtUtc = zonedDateTimeLocalToUtcIso(this.sessEnd, resolvedTz);
    if (!endsAtUtc) {
      const msg = `End time is invalid or does not exist in ${resolvedTz}.`;
      this.sessionError.set(msg);
      this.sessionFieldErrors.set({ endsatutc: [msg] });
      return;
    }

    const startMs = Date.parse(startsAtUtc);
    const endMs = Date.parse(endsAtUtc);
    const rangeErrors: string[] = [];
    if (endMs <= startMs) {
      rangeErrors.push('End time must be after start time.');
    }
    if (detail) {
      const eventStartMs = Date.parse(detail.startsAtUtc);
      const eventEndMs = Date.parse(detail.endsAtUtc);
      if (
        startMs < eventStartMs ||
        startMs > eventEndMs ||
        endMs < eventStartMs ||
        endMs > eventEndMs
      ) {
        rangeErrors.push(
          `Session must be within the event window (${formatEventTimeRange(detail.startsAtUtc, detail.endsAtUtc, resolvedTz)}).`
        );
      }
    }
    if (rangeErrors.length > 0) {
      this.sessionError.set(rangeErrors.join(' '));
      this.sessionFieldErrors.set({ range: rangeErrors });
      return;
    }

    const callbacks = {
      onSuccess: () => this.cancelEditSession(),
      onError: (msg: string, fieldErrors?: Record<string, string[]>) => {
        this.sessionError.set(msg);
        this.sessionFieldErrors.set(fieldErrors ?? {});
      },
    };
    const sid = this.editingSessionId();
    if (sid) {
      this.facade.updateSession(
        eventId,
        sid,
        {
          title,
          startsAtUtc,
          endsAtUtc,
          hostName: this.editingSessionHostName,
          sortOrder: this.editingSessionSortOrder ?? 0,
        },
        callbacks
      );
    } else {
      this.facade.createSession(
        eventId,
        {
          title,
          startsAtUtc,
          endsAtUtc,
          sortOrder: 1,
        },
        callbacks
      );
    }
  }

  onAttendanceChange(eventId: string, registrationId: string, status: AttendanceStatus): void {
    this.facade.updateAttendance(eventId, registrationId, status);
  }

  confirmPublishEvent(detail: AdminEventDetailDto, ev?: Event): void {
    const sessionWord = detail.sessions.length === 1 ? 'session' : 'sessions';
    this.openModal(
      {
        type: 'publish_event',
        eventId: detail.id,
        label: detail.title,
        schedule: formatEventTimeRange(detail.startsAtUtc, detail.endsAtUtc, detail.timezone),
        meta: `Delivery mode: ${detail.deliveryMode} · ${detail.sessions.length} ${sessionWord}`,
        deliveryMode: detail.deliveryMode,
      },
      (ev?.currentTarget as HTMLElement) ?? undefined
    );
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
    action: {
      type: 'publish_event' | 'cancel_event' | 'delete_session' | 'create_zoom' | 'update_zoom' | 'delete_zoom';
      eventId: string;
      sessionId?: string;
      label: string;
      schedule?: string;
      meta?: string;
      deliveryMode?: DeliveryMode;
    },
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
    const detail = this.facade.selectedEvent();
    if (detail && !this.isZoomSupportedForEvent(detail)) {
      return;
    }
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

    if (action.type === 'publish_event') {
      this.facade.publishEvent(action.eventId, callbacks);
    } else if (action.type === 'cancel_event') {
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
