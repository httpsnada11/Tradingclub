import { HttpErrorResponse } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { AdminEventsApiService } from './admin-events-api.service';
import {
  AdminEventDetailDto,
  AdminEventListItemDto,
  AdminEventZoomMeetingDto,
  AdminRegistrationDto,
  AsyncState,
  AttendanceStatus,
  UpsertEventRequest,
  UpsertSessionRequest,
} from './events.types';

export interface MutationCallbacks {
  onSuccess?: () => void;
  onError?: (error: string, fieldErrors?: Record<string, string[]>) => void;
}

@Injectable()
export class AdminEventsFacade {
  private readonly api = inject(AdminEventsApiService);

  readonly listState = signal<AsyncState<AdminEventListItemDto[]>>({
    status: 'idle',
    data: [],
    error: null,
  });

  readonly detailState = signal<AsyncState<AdminEventDetailDto | null>>({
    status: 'idle',
    data: null,
    error: null,
  });

  readonly registrationsState = signal<AsyncState<AdminRegistrationDto[]>>({
    status: 'idle',
    data: [],
    error: null,
  });

  readonly mutationLoading = signal(false);
  readonly mutationError = signal<string | null>(null);
  readonly mutationSuccess = signal<string | null>(null);

  readonly zoomStates = signal<Record<string, AsyncState<AdminEventZoomMeetingDto | null>>>({});
  readonly zoomMutationLoading = signal<Record<string, boolean>>({});

  readonly events = computed(() => this.listState().data);
  readonly selectedEvent = computed(() => this.detailState().data);
  readonly registrations = computed(() => this.registrationsState().data);

  loadEvents(page = 1, pageSize = 20): void {
    this.listState.update((s) => ({ ...s, status: 'loading', error: null }));
    this.api.getEvents(page, pageSize).subscribe({
      next: (res) => {
        this.listState.set({
          status: res.items.length === 0 ? 'empty' : 'ready',
          data: res.items,
          error: null,
        });
      },
      error: (err) => {
        this.listState.set({
          status: 'error',
          data: [],
          error: this.extractError(err, 'Failed to load events.'),
        });
      },
    });
  }

  loadEvent(
    id: string,
    onLoaded?: (ev: AdminEventDetailDto) => void,
    onError?: (error: string) => void
  ): void {
    this.detailState.set({ status: 'loading', data: null, error: null });
    this.api.getEventById(id).subscribe({
      next: (ev) => {
        this.detailState.set({ status: 'ready', data: ev, error: null });
        onLoaded?.(ev);
      },
      error: (err) => {
        const msg = this.extractError(err, 'Failed to load event.');
        this.detailState.set({
          status: 'error',
          data: null,
          error: msg,
        });
        onError?.(msg);
      },
    });
  }

  loadRegistrations(eventId: string, page = 1, pageSize = 20): void {
    this.registrationsState.update((s) => ({ ...s, status: 'loading', error: null }));
    this.api.getRegistrations(eventId, page, pageSize).subscribe({
      next: (res) => {
        this.registrationsState.set({
          status: res.items.length === 0 ? 'empty' : 'ready',
          data: res.items,
          error: null,
        });
      },
      error: (err) => {
        this.registrationsState.set({
          status: 'error',
          data: [],
          error: this.extractError(err, 'Failed to load registrations.'),
        });
      },
    });
  }

  createEvent(
    body: UpsertEventRequest,
    onSuccess?: (ev: AdminEventDetailDto) => void,
    onError?: (error: string, fieldErrors?: Record<string, string[]>) => void
  ): void {
    if (this.mutationLoading()) return;
    this.mutationLoading.set(true);
    this.mutationError.set(null);
    this.mutationSuccess.set(null);
    this.api.createEvent(body).subscribe({
      next: (ev) => {
        this.mutationLoading.set(false);
        this.mutationSuccess.set(`Event "${ev.title}" created as draft.`);
        this.loadEvents();
        onSuccess?.(ev);
      },
      error: (err) => {
        const parsed = this.extractErrorDetails(err, 'Failed to create event.');
        this.mutationLoading.set(false);
        this.mutationError.set(parsed.message);
        onError?.(parsed.message, parsed.fieldErrors);
      },
    });
  }

  updateEvent(id: string, body: UpsertEventRequest, callbacks?: MutationCallbacks): void {
    if (this.mutationLoading()) return;
    this.mutationLoading.set(true);
    this.mutationError.set(null);
    this.mutationSuccess.set(null);
    this.api.updateEvent(id, body).subscribe({
      next: (ev) => {
        this.mutationLoading.set(false);
        this.mutationSuccess.set(`Event "${ev.title}" updated.`);
        this.detailState.set({ status: 'ready', data: ev, error: null });
        this.loadEvents();
        callbacks?.onSuccess?.();
      },
      error: (err) => {
        const parsed = this.extractErrorDetails(err, 'Failed to update event.');
        this.mutationLoading.set(false);
        this.mutationError.set(parsed.message);
        callbacks?.onError?.(parsed.message, parsed.fieldErrors);
      },
    });
  }

  publishEvent(id: string, callbacks?: MutationCallbacks): void {
    this.runEventAction(id, () => this.api.publishEvent(id), 'Event published and visible to customers.', callbacks);
  }

  cancelEvent(id: string, callbacks?: MutationCallbacks): void {
    this.runEventAction(id, () => this.api.cancelEvent(id), 'Event cancelled.', callbacks);
  }

  completeEvent(id: string): void {
    this.runEventAction(id, () => this.api.completeEvent(id), 'Event marked completed.');
  }

  createSession(eventId: string, body: UpsertSessionRequest, callbacks?: MutationCallbacks): void {
    if (this.mutationLoading()) return;
    this.mutationLoading.set(true);
    this.mutationError.set(null);
    this.mutationSuccess.set(null);
    this.api.createSession(eventId, body).subscribe({
      next: () => {
        this.mutationLoading.set(false);
        this.mutationSuccess.set('Session added.');
        this.loadEvent(eventId);
        callbacks?.onSuccess?.();
      },
      error: (err) => {
        const parsed = this.extractErrorDetails(err, 'Failed to create session.');
        this.mutationLoading.set(false);
        this.mutationError.set(parsed.message);
        callbacks?.onError?.(parsed.message, parsed.fieldErrors);
      },
    });
  }

  bulkCreateSessions(
    eventId: string,
    sessions: UpsertSessionRequest[],
    callbacks?: MutationCallbacks
  ): void {
    if (this.mutationLoading()) return;
    this.mutationLoading.set(true);
    this.mutationError.set(null);
    this.mutationSuccess.set(null);
    this.api.bulkCreateSessions(eventId, sessions).subscribe({
      next: (created) => {
        this.mutationLoading.set(false);
        this.mutationSuccess.set(`Created ${created.length} session(s).`);
        this.loadEvent(eventId);
        callbacks?.onSuccess?.();
      },
      error: (err) => {
        const parsed = this.extractErrorDetails(err, 'Failed to create sessions.');
        this.mutationLoading.set(false);
        this.mutationError.set(parsed.message);
        callbacks?.onError?.(parsed.message, parsed.fieldErrors);
      },
    });
  }

  updateSession(
    eventId: string,
    sessionId: string,
    body: UpsertSessionRequest,
    callbacks?: MutationCallbacks
  ): void {
    if (this.mutationLoading()) return;
    this.mutationLoading.set(true);
    this.mutationError.set(null);
    this.mutationSuccess.set(null);
    this.api.updateSession(eventId, sessionId, body).subscribe({
      next: () => {
        this.mutationLoading.set(false);
        this.mutationSuccess.set('Session updated.');
        this.loadEvent(eventId);
        callbacks?.onSuccess?.();
      },
      error: (err) => {
        const parsed = this.extractErrorDetails(err, 'Failed to update session.');
        this.mutationLoading.set(false);
        this.mutationError.set(parsed.message);
        callbacks?.onError?.(parsed.message, parsed.fieldErrors);
      },
    });
  }

  deleteSession(eventId: string, sessionId: string, callbacks?: MutationCallbacks): void {
    this.mutationLoading.set(true);
    this.mutationError.set(null);
    this.api.deleteSession(eventId, sessionId).subscribe({
      next: () => {
        this.mutationLoading.set(false);
        this.loadEvent(eventId);
        callbacks?.onSuccess?.();
      },
      error: (err) => {
        const msg = this.extractError(err, 'Failed to delete session.');
        this.mutationLoading.set(false);
        this.mutationError.set(msg);
        callbacks?.onError?.(msg);
      },
    });
  }

  updateAttendance(eventId: string, registrationId: string, status: AttendanceStatus): void {
    this.mutationLoading.set(true);
    this.mutationError.set(null);
    this.api.updateAttendance(eventId, registrationId, status).subscribe({
      next: () => {
        this.mutationLoading.set(false);
        this.mutationSuccess.set(`Attendance updated to "${status}".`);
        this.loadRegistrations(eventId);
      },
      error: (err) => {
        this.mutationLoading.set(false);
        this.mutationError.set(this.extractError(err, 'Failed to update attendance.'));
      },
    });
  }

  private runEventAction(
    id: string,
    call: () => ReturnType<AdminEventsApiService['publishEvent']>,
    successMsg = 'Action completed.',
    callbacks?: MutationCallbacks
  ): void {
    if (this.mutationLoading()) return;
    this.mutationLoading.set(true);
    this.mutationError.set(null);
    this.mutationSuccess.set(null);
    call().subscribe({
      next: (ev) => {
        this.mutationLoading.set(false);
        this.mutationSuccess.set(successMsg);
        this.detailState.set({ status: 'ready', data: ev, error: null });
        this.loadEvents();
        this.loadRegistrations(id);
        callbacks?.onSuccess?.();
      },
      error: (err) => {
        const msg = this.extractError(err, 'Event action failed.');
        this.mutationLoading.set(false);
        this.mutationError.set(msg);
        callbacks?.onError?.(msg);
      },
    });
  }

  private extractError(err: unknown, fallback: string): string {
    return this.extractErrorDetails(err, fallback).message;
  }

  private extractErrorDetails(
    err: unknown,
    fallback: string
  ): { message: string; fieldErrors: Record<string, string[]> } {
    if (err instanceof HttpErrorResponse) {
      const fieldErrors: Record<string, string[]> = {};
      const errorsObj = err.error?.errors;
      if (errorsObj && typeof errorsObj === 'object') {
        const msgs: string[] = [];
        for (const [key, value] of Object.entries(errorsObj)) {
          const list = (Array.isArray(value) ? value : [value]).filter(
            (v): v is string => typeof v === 'string' && v.trim().length > 0
          );
          if (list.length > 0) {
            fieldErrors[key.toLowerCase()] = list;
            msgs.push(...list);
          }
        }
        if (msgs.length > 0) {
          return { message: msgs.join(' '), fieldErrors };
        }
      }

      if (err.status === 0) {
        return {
          message: 'Unable to reach the server. Please check your connection and try again.',
          fieldErrors,
        };
      }

      const bodyDetail = err.error?.detail || err.error?.error;
      if (typeof bodyDetail === 'string' && bodyDetail.trim().length > 0) {
        return { message: bodyDetail.trim(), fieldErrors };
      }

      if (err.status === 401) {
        return { message: 'Your session has expired. Please sign in again.', fieldErrors };
      }
      if (err.status === 403) {
        return { message: 'You do not have permission to perform this action.', fieldErrors };
      }
      if (err.status >= 500) {
        return { message: `${fallback} Please try again shortly.`, fieldErrors };
      }

      return { message: fallback, fieldErrors };
    }
    return { message: fallback, fieldErrors: {} };
  }

  loadZoomMeeting(eventId: string, sessionId: string): void {
    const current = this.zoomStates()[sessionId];
    if (current?.status === 'loading') return;

    this.setZoomState(sessionId, { status: 'loading', data: current?.data ?? null, error: null });
    this.api.getZoomMeeting(eventId, sessionId).subscribe({
      next: (zoom) => this.setZoomState(sessionId, { status: 'ready', data: zoom, error: null }),
      error: (err) => {
        if (err instanceof HttpErrorResponse && err.status === 404) {
          this.setZoomState(sessionId, { status: 'empty', data: null, error: null });
          return;
        }
        this.setZoomState(sessionId, {
          status: 'error',
          data: current?.data ?? null,
          error: this.extractError(err, 'Failed to load Zoom meeting details.'),
        });
      },
    });
  }

  createZoomMeeting(eventId: string, sessionId: string, callbacks?: MutationCallbacks): void {
    if (this.zoomMutationLoading()[sessionId]) return;
    this.setZoomMutationLoading(sessionId, true);
    this.mutationError.set(null);
    this.mutationSuccess.set(null);

    this.api.createZoomMeeting(eventId, sessionId).subscribe({
      next: (zoom) => {
        this.setZoomMutationLoading(sessionId, false);
        this.setZoomState(sessionId, { status: 'ready', data: zoom, error: null });
        this.mutationSuccess.set(
          zoom.syncStatus === 'synced'
            ? 'Zoom meeting created and synced.'
            : 'Zoom meeting request recorded. Check sync status below.'
        );
        callbacks?.onSuccess?.();
      },
      error: (err) => {
        const msg = this.extractError(err, 'Failed to create Zoom meeting.');
        this.setZoomMutationLoading(sessionId, false);
        this.mutationError.set(msg);
        this.setZoomState(sessionId, {
          status: 'error',
          data: this.zoomStates()[sessionId]?.data ?? null,
          error: msg,
        });
        callbacks?.onError?.(msg);
      },
    });
  }

  updateZoomMeeting(eventId: string, sessionId: string, callbacks?: MutationCallbacks): void {
    if (this.zoomMutationLoading()[sessionId]) return;
    this.setZoomMutationLoading(sessionId, true);
    this.mutationError.set(null);
    this.mutationSuccess.set(null);

    this.api.updateZoomMeeting(eventId, sessionId).subscribe({
      next: (zoom) => {
        this.setZoomMutationLoading(sessionId, false);
        this.setZoomState(sessionId, { status: 'ready', data: zoom, error: null });
        this.mutationSuccess.set(
          zoom.syncStatus === 'synced'
            ? 'Zoom meeting updated and synced.'
            : 'Zoom meeting update processed. Check sync status below.'
        );
        callbacks?.onSuccess?.();
      },
      error: (err) => {
        const msg = this.extractError(err, 'Failed to update Zoom meeting.');
        this.setZoomMutationLoading(sessionId, false);
        this.mutationError.set(msg);
        this.setZoomState(sessionId, {
          status: 'error',
          data: this.zoomStates()[sessionId]?.data ?? null,
          error: msg,
        });
        callbacks?.onError?.(msg);
      },
    });
  }

  deleteZoomMeeting(eventId: string, sessionId: string, callbacks?: MutationCallbacks): void {
    if (this.zoomMutationLoading()[sessionId]) return;
    this.setZoomMutationLoading(sessionId, true);
    this.mutationError.set(null);
    this.mutationSuccess.set(null);

    this.api.deleteZoomMeeting(eventId, sessionId).subscribe({
      next: () => {
        this.setZoomMutationLoading(sessionId, false);
        this.setZoomState(sessionId, { status: 'empty', data: null, error: null });
        this.mutationSuccess.set('Zoom meeting deleted.');
        callbacks?.onSuccess?.();
      },
      error: (err) => {
        const msg = this.extractError(err, 'Failed to delete Zoom meeting.');
        this.setZoomMutationLoading(sessionId, false);
        this.mutationError.set(msg);
        this.setZoomState(sessionId, {
          status: 'error',
          data: this.zoomStates()[sessionId]?.data ?? null,
          error: msg,
        });
        callbacks?.onError?.(msg);
      },
    });
  }

  private setZoomState(sessionId: string, state: AsyncState<AdminEventZoomMeetingDto | null>): void {
    this.zoomStates.update((prev) => ({ ...prev, [sessionId]: state }));
  }

  private setZoomMutationLoading(sessionId: string, loading: boolean): void {
    this.zoomMutationLoading.update((prev) => ({ ...prev, [sessionId]: loading }));
  }
}
