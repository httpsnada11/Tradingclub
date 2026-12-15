export type Impact = 'low' | 'medium' | 'high';
export type ActualOutcome = 'none' | 'positive' | 'negative';

export type ContentLanguage = 'en' | 'es';

export type ImpactFilter = 'all' | Impact;

export type CurrencyFilter = 'all' | string;

export type SectionStatus = 'loading' | 'ready' | 'error';

export interface SectionState<T> {
  status: SectionStatus;
  data: T | null;
}

export interface CalendarTitle {
  en: string;
  es: string;
}

export interface CalendarEvent {
  id: string;
  startsAtUtc: string;
  currency: string;
  country: string;
  title: CalendarTitle;
  impact: Impact;
  forecast: string | null;
  previous: string | null;
  actual: string | null;
  unit: string | null;
  actualOutcome: ActualOutcome;
  period: string | null;
}

export interface CalendarDayCount {
  date: string;
  low: number;
  medium: number;
  high: number;
  total: number;
}

export interface CalendarStatus {
  lastReceivedUtc: string | null;
  stale: boolean;
}

export interface CalendarDayTile {
  date: string;
  weekdayLabel: string;
  dayNumber: string;
  isWeekend: boolean;
  isToday: boolean;
  counts: { low: number; medium: number; high: number };
}

export interface EventDayGroup {
  date: string;
  heading: string;
  events: CalendarEvent[];
}

export interface CalendarAnalyseRequestedEvent {
  selectedDate: string;
  timeZone: string;
  impact: ImpactFilter;
  currency: CurrencyFilter;
  eventIds: string[];
}
