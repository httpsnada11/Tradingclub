import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
  CustomerRegistrationDto,
  EventDetailDto,
  EventsQueryParams,
  PagedEventsResponse,
  RegisterEventRequest,
} from '../types/events.types';

@Injectable({ providedIn: 'root' })
export class EventsApiClient {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = '/api/events';

  getEvents(query: EventsQueryParams = {}): Observable<PagedEventsResponse> {
    let params = new HttpParams();
    if (query.page !== undefined) params = params.set('page', query.page);
    if (query.pageSize !== undefined) params = params.set('pageSize', query.pageSize);
    if (query.sort) params = params.set('sort', query.sort);
    if (query.eventType) params = params.set('eventType', query.eventType);
    if (query.deliveryMode) params = params.set('deliveryMode', query.deliveryMode);

    return this.http.get<PagedEventsResponse>(this.baseUrl, { params });
  }

  getEventBySlug(slug: string): Observable<EventDetailDto> {
    return this.http.get<EventDetailDto>(`${this.baseUrl}/${encodeURIComponent(slug)}`);
  }

  register(eventId: string, body: RegisterEventRequest): Observable<CustomerRegistrationDto> {
    return this.http.post<CustomerRegistrationDto>(
      `${this.baseUrl}/${encodeURIComponent(eventId)}/registrations`,
      {
        eventSessionId: body.eventSessionId ?? null,
        recordingConsent: body.recordingConsent,
      }
    );
  }

  cancelMyRegistration(eventId: string): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/${encodeURIComponent(eventId)}/registrations/me`);
  }
}
