export type EventType = 'webinar' | 'live' | 'meetup';
export type EventStatus = 'draft' | 'published' | 'cancelled' | 'completed';
export type DeliveryMode = 'online' | 'in_person' | 'hybrid';
export type RegistrationStatus = 'registered' | 'cancelled';
export type AttendanceStatus = 'pending' | 'attended' | 'no_show';

export interface EventSessionDto {
  id: string;
  eventId: string;
  title: string;
  startsAtUtc: string;
  endsAtUtc: string;
  hostName: string | null;
  joinUrl: string | null;
  sortOrder: number;
}

export interface EventListItemDto {
  id: string;
  slug: string;
  title: string;
  eventType: EventType;
  status: EventStatus;
  deliveryMode: DeliveryMode;
  startsAtUtc: string;
  endsAtUtc: string;
  timezone: string;
  capacity: number | null;
  registeredCount: number;
  availableSeats: number | null;
  recordingEnabled: boolean;
}

export interface EventDetailDto extends EventListItemDto {
  description: string | null;
  location: string | null;
  meetingUrl: string | null;
  zoomMeetingId: string | null;
  createdByUserId: string;
  createdAtUtc: string;
  updatedAtUtc: string;
  sessions: EventSessionDto[];
  myRegistration?: CustomerRegistrationDto | null;
}

export interface PagedEventsResponse {
  items: EventListItemDto[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface EventsQueryParams {
  page?: number;
  pageSize?: number;
  sort?: 'startsAtAsc' | 'startsAtDesc';
  eventType?: EventType;
  deliveryMode?: DeliveryMode;
}

export interface RegisterEventRequest {
  eventSessionId?: string | null;
  recordingConsent: boolean;
}

export interface CustomerRegistrationDto {
  id: string;
  eventId: string;
  eventSessionId: string | null;
  status: RegistrationStatus;
  attendanceStatus: AttendanceStatus;
  recordingConsentAtUtc: string | null;
  registeredAtUtc: string;
}

export type AsyncStatus = 'idle' | 'loading' | 'ready' | 'empty' | 'error';

export interface AsyncState<T> {
  status: AsyncStatus;
  data: T;
  error: string | null;
}
