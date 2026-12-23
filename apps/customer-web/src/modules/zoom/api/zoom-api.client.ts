import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiClient, QueryParams } from '../../../shared/http/api-client';
import { ZoomEventDetailDto, ZoomEventsPageDto } from '../types/zoom.types';

export interface ZoomEventListRequest {
  from?: string;
  to?: string;
  upcoming?: boolean;
  sort?: 'startsAtAsc' | 'startsAtDesc';
  pageSize?: number;
}

/**
 * Read-only view over the existing Events customer API. Events stays the source
 * of truth; this client never writes and never touches admin or Zoom internals.
 */
@Injectable({ providedIn: 'root' })
export class ZoomApiClient {
  private readonly api = inject(ApiClient);

  listEvents(request: ZoomEventListRequest): Observable<ZoomEventsPageDto> {
    const params: QueryParams = {
      page: 1,
      pageSize: request.pageSize ?? 100,
      sort: request.sort ?? 'startsAtAsc',
      from: request.from,
      to: request.to,
      upcoming: request.upcoming,
    };
    return this.api.get<ZoomEventsPageDto>('/events', params);
  }

  getEventBySlug(slug: string): Observable<ZoomEventDetailDto> {
    return this.api.get<ZoomEventDetailDto>(`/events/${encodeURIComponent(slug)}`);
  }
}
