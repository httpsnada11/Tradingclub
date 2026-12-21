export type BrokerVerificationStatus = 'verified' | 'pending' | 'unverified';

export type SectionStatus = 'loading' | 'ready' | 'error';

export interface SectionState<T> {
  status: SectionStatus;
  data: T | null;
}

export interface BrokerStatus {
  status: BrokerVerificationStatus;
  brokerName: string | null;
  message: string;
  needsAttention: boolean;
}

export interface DashboardSummary {
  today: string;
  firstName: string;
  fullName: string;
  broker: BrokerStatus;
}

export interface NewsHeadline {
  id: string;
  title: string;
  source: string;
  publishedAt: string;
  url: string | null;
}

export interface EconomicCalendarItem {
  id: string;
  currency: string;
  event: string;
  forecast: string | null;
  time: string;
}

export interface DashboardTicker {
  news: NewsHeadline[];
  calendar: EconomicCalendarItem[];
  newsAvailable: boolean;
  calendarAvailable: boolean;
}

export type FeedItemType = 'calendar' | 'notification' | 'news';

export interface FeedItem {
  id: string;
  type: FeedItemType;
  title: string;
  subtitle: string;
  occurredAt: string;
  url?: string | null;
}

export interface FeedPage {
  items: FeedItem[];
  page: number;
  pageSize: number;
  total: number;
  hasMore: boolean;
}

export type EventMode = 'online' | 'youtube';

export interface UpcomingEvent {
  id: string;
  date: string;
  tags: string[];
  title: string;
  startTime: string;
  mode: EventMode;
  actionLabel: string;
  actionUrl: string;
}

export interface UpcomingEventsResponse {
  events: UpcomingEvent[];
}
