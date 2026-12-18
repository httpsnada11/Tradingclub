import { HttpErrorResponse } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { AdminEventsApiService } from './admin-events-api.service';
import {
  AdminEventDetailDto,
  AdminEventListItemDto,
  AdminRegistrationDto,
  AsyncState,
  AttendanceStatus,
  UpsertEventRequest,
  UpsertSessionRequest,
} from './events.types';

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

  loadEvent(id: string): void {
    this.detailState.set({ status: 'loading', data: null, error: null });
    this.api.getEventById(id).subscribe({
      next: (ev) => this.detailState.set({ status: 'ready', data: ev, error: null }),
      error: (err) =>
        this.detailState.set({
          status: 'error',
          data: null,
          error: this.extractError(err, 'Failed to load event.'),
        }),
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

  createEvent(body: UpsertEventRequest, onSuccess?: (ev: AdminEventDetailDto) => void): void {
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
        this.mutationLoading.set(false);
        this.mutationError.set(this.extractError(err, 'Failed to create event.'));
      },
    });
  }

  updateEvent(id: string, body: UpsertEventRequest): void {
    this.mutationLoading.set(true);
    this.mutationError.set(null);
    this.mutationSuccess.set(null);
    this.api.updateEvent(id, body).subscribe({
      next: (ev) => {
        this.mutationLoading.set(false);
        this.mutationSuccess.set(`Event "${ev.title}" updated.`);
        this.detailState.set({ status: 'ready', data: ev, error: null });
        this.loadEvents();
      },
      error: (err) => {
        this.mutationLoading.set(false);
        this.mutationError.set(this.extractError(err, 'Failed to update event.'));
      },
    });
  }

  publishEvent(id: string): void {
    this.runEventAction(id, () => this.api.publishEvent(id), 'Event published.');
  }

  cancelEvent(id: string): void {
    this.runEventAction(id, () => this.api.cancelEvent(id), 'Event cancelled.');
  }

  completeEvent(id: string): void {
    this.runEventAction(id, () => this.api.completeEvent(id), 'Event marked completed.');
  }

  createSession(eventId: string, body: UpsertSessionRequest): void {
    this.mutationLoading.set(true);
    this.mutationError.set(null);
    this.api.createSession(eventId, body).subscribe({
      next: () => {
        this.mutationLoading.set(false);
        this.loadEvent(eventId);
      },
      error: (err) => {
        this.mutationLoading.set(false);
        this.mutationError.set(this.extractError(err, 'Failed to create session.'));
      },
    });
  }

  updateSession(eventId: string, sessionId: string, body: UpsertSessionRequest): void {
    this.mutationLoading.set(true);
    this.mutationError.set(null);
    this.api.updateSession(eventId, sessionId, body).subscribe({
      next: () => {
        this.mutationLoading.set(false);
        this.loadEvent(eventId);
      },
      error: (err) => {
        this.mutationLoading.set(false);
        this.mutationError.set(this.extractError(err, 'Failed to update session.'));
      },
    });
  }

  deleteSession(eventId: string, sessionId: string): void {
    this.mutationLoading.set(true);
    this.mutationError.set(null);
    this.api.deleteSession(eventId, sessionId).subscribe({
      next: () => {
        this.mutationLoading.set(false);
        this.loadEvent(eventId);
      },
      error: (err) => {
        this.mutationLoading.set(false);
        this.mutationError.set(this.extractError(err, 'Failed to delete session.'));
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
    successMsg = 'Action completed.'
  ): void {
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
      },
      error: (err) => {
        this.mutationLoading.set(false);
        this.mutationError.set(this.extractError(err, 'Event action failed.'));
      },
    });
  }

  private extractError(err: unknown, fallback: string): string {
    if (err instanceof HttpErrorResponse) {
      const errorsObj = err.error?.errors;
      if (errorsObj && typeof errorsObj === 'object') {
        const msgs = Object.values(errorsObj).flat().filter((v): v is string => typeof v === 'string');
        if (msgs.length > 0) return msgs.join(' ');
      }
      return err.error?.detail || err.error?.error || err.message || fallback;
    }
    return fallback;
  }
}
