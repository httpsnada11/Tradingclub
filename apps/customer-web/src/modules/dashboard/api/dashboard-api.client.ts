import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiClient } from '../../../shared/http/api-client';
import {
  DashboardSummary,
  DashboardTicker,
  FeedPage,
  UpcomingEventsResponse,
} from '../types/dashboard.types';

@Injectable({ providedIn: 'root' })
export class DashboardApiClient {
  private readonly api = inject(ApiClient);
  private readonly base = '/dashboard';

  getSummary(): Observable<DashboardSummary> {
    return this.api.get<DashboardSummary>(`${this.base}/summary`);
  }

  getTicker(): Observable<DashboardTicker> {
    return this.api.get<DashboardTicker>(`${this.base}/ticker`);
  }

  getFeed(page = 1, pageSize = 6): Observable<FeedPage> {
    return this.api.get<FeedPage>(`${this.base}/feed`, { page, pageSize });
  }

  getUpcomingEvents(): Observable<UpcomingEventsResponse> {
    return this.api.get<UpcomingEventsResponse>(`${this.base}/events/upcoming`);
  }
}
