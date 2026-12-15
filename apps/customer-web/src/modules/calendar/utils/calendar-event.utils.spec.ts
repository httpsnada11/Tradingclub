import { CalendarEvent } from '../types/calendar.types';
import {
  actualOutlook,
  buildCurrencyOptions,
  filterEvents,
  flagFor,
  matchesFilters,
} from './calendar-event.utils';

function event(overrides: Partial<CalendarEvent> = {}): CalendarEvent {
  return {
    id: 'evt-1',
    startsAtUtc: '2026-01-01T13:30:00.000Z',
    currency: 'USD',
    country: 'US',
    title: { en: 'CPI', es: 'IPC' },
    impact: 'high',
    forecast: '0.3%',
    previous: '0.2%',
    actual: null,
    unit: '%',
    actualOutcome: 'none',
    period: 'Jan',
    ...overrides,
  };
}

describe('calendar event utils', () => {
  it('builds currency chips from distinct API currencies in stable order', () => {
    expect(buildCurrencyOptions(['usd', 'eur', 'USD', 'GLOBAL', 'sek', 'aud'])).toEqual([
      'AUD',
      'EUR',
      'SEK',
      'USD',
      'GLOBAL',
    ]);
    expect(buildCurrencyOptions(['KRW', 'ZAR', 'NOK', 'MXN', 'NZD'])).toEqual([
      'KRW',
      'MXN',
      'NOK',
      'NZD',
      'ZAR',
    ]);
  });

  it('matches impact and currency filters', () => {
    expect(matchesFilters(event(), 'all', 'all')).toBeTrue();
    expect(matchesFilters(event(), 'high', 'usd')).toBeTrue();
    expect(matchesFilters(event(), 'medium', 'USD')).toBeFalse();
    expect(matchesFilters(event(), 'high', 'EUR')).toBeFalse();
    expect(matchesFilters(event(), 'all', 'GLOBAL')).toBeFalse();
  });

  it('filters event lists without mutating the source', () => {
    const events = [event(), event({ id: 'evt-2', impact: 'low', currency: 'EUR' })];
    const filtered = filterEvents(events, 'low', 'all');
    expect(filtered.map((item) => item.id)).toEqual(['evt-2']);
    expect(events.length).toBe(2);
  });

  it('uses the provider outcome flag for actual direction', () => {
    expect(actualOutlook(event({ actual: '0.4%', actualOutcome: 'positive' }))).toBe('better');
    expect(actualOutlook(event({ actual: '0.1%', actualOutcome: 'negative' }))).toBe('worse');
    expect(actualOutlook(event({ actual: '0.3%', actualOutcome: 'none' }))).toBeNull();
  });

  it('does not infer outlook from equal actual and forecast when outcome is provided', () => {
    expect(actualOutlook(event({ forecast: '4.6', actual: '4.6', actualOutcome: 'none' }))).toBeNull();
    expect(actualOutlook(event({ forecast: '4.6', actual: '4.6', actualOutcome: 'positive' }))).toBe('better');
    expect(actualOutlook(event({ forecast: '4.6', actual: '4.6', actualOutcome: 'negative' }))).toBe('worse');
  });

  it('resolves flags with a neutral fallback', () => {
    expect(flagFor('USD')).toBe('\uD83C\uDDFA\uD83C\uDDF8');
    expect(flagFor('BRL')).toBe('\uD83C\uDDE7\uD83C\uDDF7');
    expect(flagFor('HKD')).toBe('\uD83C\uDDED\uD83C\uDDF0');
    expect(flagFor('INR')).toBe('\uD83C\uDDEE\uD83C\uDDF3');
    expect(flagFor('global')).toBe('\uD83C\uDF10');
    expect(flagFor('XYZ')).toBe('\uD83C\uDF10');
  });
});

