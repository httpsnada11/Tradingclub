import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
  AdminEventDetailDto,
  AdminEventSessionDto,
  AdminEventZoomMeetingDto,
  AdminRegistrationDto,
  AttendanceStatus,
  PagedAdminEventsResponse,
  PagedAdminRegistrationsResponse,
  UpsertEventRequest,
  UpsertSessionRequest,
} from './events.types';

@Injectable({ providedIn: 'root' })
export class AdminEventsApiService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = '/api/admin/events';

  getEvents(page = 1, pageSize = 20): Observable<PagedAdminEventsResponse> {
    const params = new HttpParams().set('page', page).set('pageSize', pageSize);
    return this.http.get<PagedAdminEventsResponse>(this.baseUrl, { params });
  }

  createEvent(body: UpsertEventRequest): Observable<AdminEventDetailDto> {
    return this.http.post<AdminEventDetailDto>(this.baseUrl, body);
  }

  getEventById(id: string): Observable<AdminEventDetailDto> {
    return this.http.get<AdminEventDetailDto>(`${this.baseUrl}/${encodeURIComponent(id)}`);
  }

  updateEvent(id: string, body: UpsertEventRequest): Observable<AdminEventDetailDto> {
    return this.http.put<AdminEventDetailDto>(`${this.baseUrl}/${encodeURIComponent(id)}`, body);
  }

  publishEvent(id: string): Observable<AdminEventDetailDto> {
    return this.http.post<AdminEventDetailDto>(`${this.baseUrl}/${encodeURIComponent(id)}/publish`, {});
  }

  cancelEvent(id: string): Observable<AdminEventDetailDto> {
    return this.http.post<AdminEventDetailDto>(`${this.baseUrl}/${encodeURIComponent(id)}/cancel`, {});
  }

  completeEvent(id: string): Observable<AdminEventDetailDto> {
    return this.http.post<AdminEventDetailDto>(`${this.baseUrl}/${encodeURIComponent(id)}/complete`, {});
  }

  createSession(eventId: string, body: UpsertSessionRequest): Observable<AdminEventSessionDto> {
    return this.http.post<AdminEventSessionDto>(
      `${this.baseUrl}/${encodeURIComponent(eventId)}/sessions`,
      body
    );
  }

  bulkCreateSessions(
    eventId: string,
    sessions: UpsertSessionRequest[]
  ): Observable<AdminEventSessionDto[]> {
    return this.http.post<AdminEventSessionDto[]>(
      `${this.baseUrl}/${encodeURIComponent(eventId)}/sessions/bulk`,
      { sessions }
    );
  }

  updateSession(
    eventId: string,
    sessionId: string,
    body: UpsertSessionRequest
  ): Observable<AdminEventSessionDto> {
    return this.http.put<AdminEventSessionDto>(
      `${this.baseUrl}/${encodeURIComponent(eventId)}/sessions/${encodeURIComponent(sessionId)}`,
      body
    );
  }

  deleteSession(eventId: string, sessionId: string): Observable<void> {
    return this.http.delete<void>(
      `${this.baseUrl}/${encodeURIComponent(eventId)}/sessions/${encodeURIComponent(sessionId)}`
    );
  }

  createZoomMeeting(eventId: string, sessionId: string): Observable<AdminEventZoomMeetingDto> {
    return this.http.post<AdminEventZoomMeetingDto>(this.sessionZoomUrl(eventId, sessionId), {});
  }

  getZoomMeeting(eventId: string, sessionId: string): Observable<AdminEventZoomMeetingDto> {
    return this.http.get<AdminEventZoomMeetingDto>(this.sessionZoomUrl(eventId, sessionId));
  }

  updateZoomMeeting(eventId: string, sessionId: string): Observable<AdminEventZoomMeetingDto> {
    return this.http.put<AdminEventZoomMeetingDto>(this.sessionZoomUrl(eventId, sessionId), {});
  }

  deleteZoomMeeting(eventId: string, sessionId: string): Observable<void> {
    return this.http.delete<void>(this.sessionZoomUrl(eventId, sessionId));
  }

  getRegistrations(
    eventId: string,
    page = 1,
    pageSize = 20
  ): Observable<PagedAdminRegistrationsResponse> {
    const params = new HttpParams().set('page', page).set('pageSize', pageSize);
    return this.http.get<PagedAdminRegistrationsResponse>(
      `${this.baseUrl}/${encodeURIComponent(eventId)}/registrations`,
      { params }
    );
  }

  updateAttendance(
    eventId: string,
    registrationId: string,
    attendanceStatus: AttendanceStatus
  ): Observable<AdminRegistrationDto> {
    return this.http.patch<AdminRegistrationDto>(
      `${this.baseUrl}/${encodeURIComponent(eventId)}/registrations/${encodeURIComponent(registrationId)}/attendance`,
      { attendanceStatus }
    );
  }

  private sessionZoomUrl(eventId: string, sessionId: string): string {
    return `${this.baseUrl}/${encodeURIComponent(eventId)}/sessions/${encodeURIComponent(sessionId)}/zoom`;
  }
}
