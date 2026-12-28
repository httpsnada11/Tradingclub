export type ZoomDeliveryMode = 'online' | 'offline' | 'hybrid';

export interface ZoomEventListItemDto {
  id: string;
  slug: string;
  title: string;
  eventType: string;
  deliveryMode: ZoomDeliveryMode;
  startsAtUtc: string;
  endsAtUtc: string;
  timezone: string;
  isRegistered: boolean;
  myRegistrationStatus: string | null;
}

export interface ZoomEventSessionDto {
  id: string;
  eventId: string;
  title: string;
  startsAtUtc: string;
  endsAtUtc: string;
  hostName: string | null;
  joinUrl: string | null;
  sortOrder: number;
}

export interface ZoomMyRegistrationDto {
  id: string;
  eventId: string;
  eventSessionId: string | null;
  status: 'registered' | 'cancelled';
  attendanceStatus: string;
}

export interface ZoomEventDetailDto {
  id: string;
  slug: string;
  title: string;
  status: string;
  deliveryMode: ZoomDeliveryMode;
  startsAtUtc: string;
  endsAtUtc: string;
  timezone: string;
  meetingUrl: string | null;
  recordingEnabled: boolean;
  sessions: ZoomEventSessionDto[];
  myRegistration: ZoomMyRegistrationDto | null;
}

export interface ZoomEventsPageDto {
  items: ZoomEventListItemDto[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface ZoomSessionView {
  key: string;
  sessionId: string;
  eventId: string;
  eventSlug: string;
  eventTitle: string;
  title: string;
  hostName: string | null;
  startsAt: Date;
  endsAt: Date;
  durationMinutes: number;
  joinUrl: string | null;
  registered: boolean;
}

export interface ZoomDayView {
  key: string;
  date: Date;
  isToday: boolean;
  isPast: boolean;
  sessionCount: number;
}
