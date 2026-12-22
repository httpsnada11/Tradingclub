import { HttpErrorResponse } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { EventsApiClient } from '../api/events-api.client';
import {
  AsyncState,
  CustomerRegistrationDto,
  EventDetailDto,
  EventListItemDto,
  EventsQueryParams,
  RegisterEventRequest,
} from '../types/events.types';

@Injectable()
export class EventsFacade {
  private readonly api = inject(EventsApiClient);

  readonly listState = signal<AsyncState<EventListItemDto[]>>({
    status: 'idle',
    data: [],
    error: null,
  });

  readonly detailState = signal<AsyncState<EventDetailDto | null>>({
    status: 'idle',
    data: null,
    error: null,
  });

  readonly registrationState = signal<AsyncState<CustomerRegistrationDto | null>>({
    status: 'idle',
    data: null,
    error: null,
  });

  readonly totalCount = signal(0);
  readonly events = computed(() => this.listState().data);
  readonly selectedEvent = computed(() => this.detailState().data);
  readonly registration = computed(() => this.registrationState().data);

  loadEvents(query: EventsQueryParams = {}): void {
    this.listState.update((s) => ({ ...s, status: 'loading', error: null }));
    this.api.getEvents(query).subscribe({
      next: (res) => {
        this.totalCount.set(res.totalCount);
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

  loadEventBySlug(slug: string): void {
    this.detailState.set({ status: 'loading', data: null, error: null });
    this.api.getEventBySlug(slug).subscribe({
      next: (event) => {
        this.detailState.set({ status: 'ready', data: event, error: null });
      },
      error: (err) => {
        this.detailState.set({
          status: 'error',
          data: null,
          error: this.extractError(err, 'Failed to load event details.'),
        });
      },
    });
  }

  register(eventId: string, request: RegisterEventRequest, onSuccess?: () => void): void {
    this.registrationState.update((s) => ({ ...s, status: 'loading', error: null }));
    this.api.register(eventId, request).subscribe({
      next: (reg) => {
        this.registrationState.set({ status: 'ready', data: reg, error: null });
        onSuccess?.();
      },
      error: (err) => {
        this.registrationState.update((s) => ({
          ...s,
          status: 'error',
          error: this.extractError(err, 'Registration failed.'),
        }));
      },
    });
  }

  cancelRegistration(eventId: string, onSuccess?: () => void, onError?: (msg: string) => void): void {
    this.registrationState.update((s) => ({ ...s, status: 'loading', error: null }));
    this.api.cancelMyRegistration(eventId).subscribe({
      next: () => {
        this.registrationState.set({ status: 'empty', data: null, error: null });
        onSuccess?.();
      },
      error: (err) => {
        const msg = this.extractError(err, 'Cancellation failed.');
        this.registrationState.update((s) => ({
          ...s,
          status: 'error',
          error: msg,
        }));
        onError?.(msg);
      },
    });
  }

  private extractError(err: unknown, fallback: string): string {
    if (err instanceof HttpErrorResponse) {
      return err.error?.detail || err.error?.error || err.message || fallback;
    }
    return fallback;
  }
}
