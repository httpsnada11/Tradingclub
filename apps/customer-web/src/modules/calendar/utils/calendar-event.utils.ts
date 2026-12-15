import { ActualOutcome, CalendarEvent, CurrencyFilter, ImpactFilter } from '../types/calendar.types';

const FLAGS: Record<string, string> = {
  AUD: '\uD83C\uDDE6\uD83C\uDDFA',
  BRL: '\uD83C\uDDE7\uD83C\uDDF7',
  CAD: '\uD83C\uDDE8\uD83C\uDDE6',
  CHF: '\uD83C\uDDE8\uD83C\uDDED',
  CNY: '\uD83C\uDDE8\uD83C\uDDF3',
  EUR: '\uD83C\uDDEA\uD83C\uDDFA',
  GBP: '\uD83C\uDDEC\uD83C\uDDE7',
  HKD: '\uD83C\uDDED\uD83C\uDDF0',
  INR: '\uD83C\uDDEE\uD83C\uDDF3',
  JPY: '\uD83C\uDDEF\uD83C\uDDF5',
  MXN: '\uD83C\uDDF2\uD83C\uDDFD',
  NZD: '\uD83C\uDDF3\uD83C\uDDFF',
  SGD: '\uD83C\uDDF8\uD83C\uDDEC',
  USD: '\uD83C\uDDFA\uD83C\uDDF8',
  ZAR: '\uD83C\uDDFF\uD83C\uDDE6',
  GLOBAL: '\uD83C\uDF10',
};

export function flagFor(currency: string): string {
  return FLAGS[currency.toUpperCase()] ?? '\uD83C\uDF10';
}

export function buildCurrencyOptions(currencies: Iterable<string>): string[] {
  const set = new Set([...currencies].map((currency) => currency.toUpperCase().trim()).filter(Boolean));
  const sorted = [...set].filter((currency) => currency !== 'GLOBAL').sort((left, right) => left.localeCompare(right));
  return set.has('GLOBAL') ? [...sorted, 'GLOBAL'] : sorted;
}

export function matchesFilters(
  event: CalendarEvent,
  impact: ImpactFilter,
  currency: CurrencyFilter,
): boolean {
  const impactMatches = impact === 'all' || event.impact === impact;
  const currencyMatches =
    currency === 'all' || event.currency.toUpperCase() === currency.toUpperCase();
  return impactMatches && currencyMatches;
}

export function filterEvents(
  events: CalendarEvent[],
  impact: ImpactFilter,
  currency: CurrencyFilter,
): CalendarEvent[] {
  return events.filter((event) => matchesFilters(event, impact, currency));
}

export type ActualOutlook = 'better' | 'worse' | null;

export function actualOutlook(event: CalendarEvent): ActualOutlook {
  const outcome: ActualOutcome | undefined = event.actualOutcome;
  if (outcome === 'positive') {
    return 'better';
  }
  if (outcome === 'negative') {
    return 'worse';
  }
  return null;
}

export function isPastEvent(event: CalendarEvent, nowMs: number): boolean {
  return new Date(event.startsAtUtc).getTime() < nowMs;
}
