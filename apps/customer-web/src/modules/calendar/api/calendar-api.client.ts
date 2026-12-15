import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiClient } from '../../../shared/http/api-client';
import {
  CalendarDayCount,
  CalendarEvent,
  CalendarStatus,
  ContentLanguage,
  CurrencyFilter,
  ImpactFilter,
} from '../types/calendar.types';

@Injectable({ providedIn: 'root' })
export class CalendarApiClient {
  private readonly api = inject(ApiClient);
  private readonly base = '/calendar';

  getEvents(
    from: string,
    to: string,
    impact: ImpactFilter,
    currency: CurrencyFilter,
    lang: ContentLanguage,
  ): Observable<CalendarEvent[]> {
    return this.api.get<CalendarEvent[]>(`${this.base}/events`, {
      from,
      to,
      impact: impact === 'all' ? undefined : impact,
      currency: currency === 'all' ? undefined : currency,
      lang,
    });
  }

  getDays(from: string, to: string, timeZone: string): Observable<CalendarDayCount[]> {
    return this.api.get<CalendarDayCount[]>(`${this.base}/days`, { from, to, tz: timeZone });
  }

  getNextHighImpact(): Observable<CalendarEvent | null> {
    return this.api.get<CalendarEvent | null>(`${this.base}/next-high-impact`);
  }

  getStatus(): Observable<CalendarStatus> {
    return this.api.get<CalendarStatus>(`${this.base}/status`);
  }
}
