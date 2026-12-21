export interface MarketSessionConfig {
  readonly id: string;
  readonly cityKey: string;
  readonly timeZone: string;
  readonly openHour: number;
  readonly closeHour: number;
}

export const MARKET_SESSIONS: readonly MarketSessionConfig[] = [
  {
    id: 'sydney',
    cityKey: 'marketClock.city.sydney',
    timeZone: 'Australia/Sydney',
    openHour: 8,
    closeHour: 17,
  },
  {
    id: 'tokyo',
    cityKey: 'marketClock.city.tokyo',
    timeZone: 'Asia/Tokyo',
    openHour: 9,
    closeHour: 18,
  },
  {
    id: 'london',
    cityKey: 'marketClock.city.london',
    timeZone: 'Europe/London',
    openHour: 8,
    closeHour: 17,
  },
  {
    id: 'new-york',
    cityKey: 'marketClock.city.newYork',
    timeZone: 'America/New_York',
    openHour: 8,
    closeHour: 17,
  },
] as const;
