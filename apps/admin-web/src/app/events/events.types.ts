export type EventType = 'webinar' | 'live' | 'meetup';
export type EventStatus = 'draft' | 'published' | 'cancelled' | 'completed';
export type DeliveryMode = 'online' | 'offline' | 'hybrid';
export type RegistrationStatus = 'registered' | 'cancelled';
export type AttendanceStatus = 'pending' | 'attended' | 'no_show';
export type ZoomSyncStatus = 'not_synced' | 'syncing' | 'synced' | 'failed' | 'not_found';

export interface AdminEventZoomMeetingDto {
  eventId: string;
  sessionId: string;
  hasLocalLink: boolean;
  zoomMeetingId: string | null;
  syncStatus: ZoomSyncStatus;
  lastSyncedAtUtc: string | null;
  lastSyncErrorCode: string | null;
  topic: string | null;
  startTime: string | null;
  duration: number | null;
  timezone: string | null;
  zoomStatus: string | null;
}

export interface AdminEventSessionDto {
  id: string;
  eventId: string;
  title: string;
  startsAtUtc: string;
  endsAtUtc: string;
  hostName: string | null;
  joinUrl: string | null;
  sortOrder: number;
}

export interface AdminEventListItemDto {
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

export interface AdminEventDetailDto extends AdminEventListItemDto {
  description: string | null;
  location: string | null;
  meetingUrl: string | null;
  zoomMeetingId: string | null;
  createdByUserId: string;
  createdAtUtc: string;
  updatedAtUtc: string;
  sessions: AdminEventSessionDto[];
}

export interface PagedAdminEventsResponse {
  items: AdminEventListItemDto[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface UpsertEventRequest {
  slug: string;
  title: string;
  description?: string | null;
  eventType: EventType;
  deliveryMode: DeliveryMode;
  startsAtUtc: string;
  endsAtUtc: string;
  timezone: string;
  location?: string | null;
  meetingUrl?: string | null;
  capacity?: number | null;
  recordingEnabled: boolean;
  zoomMeetingId?: string | null;
}

export interface UpsertSessionRequest {
  title: string;
  startsAtUtc: string;
  endsAtUtc: string;
  hostName?: string | null;
  joinUrl?: string | null;
  sortOrder: number;
}

export interface AdminRegistrationDto {
  registrationId: string;
  eventId: string;
  eventSessionId: string | null;
  userId: string;
  userFullName: string;
  userEmail: string;
  status: RegistrationStatus;
  attendanceStatus: AttendanceStatus;
  recordingConsentAtUtc: string | null;
  registeredAtUtc: string;
  cancelledAtUtc: string | null;
}

export interface PagedAdminRegistrationsResponse {
  items: AdminRegistrationDto[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export type AsyncStatus = 'idle' | 'loading' | 'ready' | 'empty' | 'error';

export interface AsyncState<T> {
  status: AsyncStatus;
  data: T;
  error: string | null;
}
