import {
  CalendarDayCount,
  CalendarDayTile,
  CalendarEvent,
  EventDayGroup,
} from '../types/calendar.types';

const EN_CA_DATE = 'en-CA';

interface CivilDate {
  year: number;
  month: number;
  day: number;
}

export function parseIsoDate(dateIso: string): CivilDate {
  const [year, month, day] = dateIso.split('-').map(Number);
  return { year, month, day };
}

function formatIsoDateUtc(date: Date): string {
  const year = date.getUTCFullYear();
  const month = String(date.getUTCMonth() + 1).padStart(2, '0');
  const day = String(date.getUTCDate()).padStart(2, '0');
  return `${year}-${month}-${day}`;
}

export function addDaysToIso(dateIso: string, days: number): string {
  const { year, month, day } = parseIsoDate(dateIso);
  const date = new Date(Date.UTC(year, month - 1, day));
  date.setUTCDate(date.getUTCDate() + days);
  return formatIsoDateUtc(date);
}

export function todayInTimeZone(now: Date, timeZone: string): string {
  const parts = new Intl.DateTimeFormat(EN_CA_DATE, {
    timeZone,
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
  }).formatToParts(now);
  const value = (type: string): string =>
    parts.find((part) => part.type === type)?.value ?? '00';
  return `${value('year')}-${value('month')}-${value('day')}`;
}

export function localDateKey(instantIso: string, timeZone: string): string {
  return todayInTimeZone(new Date(instantIso), timeZone);
}

function offsetMsFor(timeZone: string, date: Date): number {
  const parts = new Intl.DateTimeFormat('en-US', {
    timeZone,
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
    second: '2-digit',
    hourCycle: 'h23',
  }).formatToParts(date);
  const values: Record<string, number> = {};
  for (const part of parts) {
    if (part.type !== 'literal') {
      values[part.type] = Number(part.value);
    }
  }
  const asUtc = Date.UTC(
    values['year'],
    values['month'] - 1,
    values['day'],
    values['hour'],
    values['minute'],
    values['second'],
  );
  return asUtc - date.getTime();
}

export function zonedTimeToUtc(
  dateIso: string,
  timeZone: string,
  hours = 0,
  minutes = 0,
): Date {
  const { year, month, day } = parseIsoDate(dateIso);
  const utcGuess = Date.UTC(year, month - 1, day, hours, minutes, 0);
  let timestamp = utcGuess - offsetMsFor(timeZone, new Date(utcGuess));
  timestamp = utcGuess - offsetMsFor(timeZone, new Date(timestamp));
  return new Date(timestamp);
}

export function localDayRangeToUtc(
  startIso: string,
  endIso: string,
  timeZone: string,
): { from: string; to: string } {
  const from = zonedTimeToUtc(startIso, timeZone);
  const endExclusive = zonedTimeToUtc(addDaysToIso(endIso, 1), timeZone);
  return {
    from: from.toISOString(),
    to: new Date(endExclusive.getTime() - 1).toISOString(),
  };
}

export function generateDateStrip(
  startIso: string,
  count: number,
  options: {
    locale: string;
    timeZone: string;
    todayIso?: string;
    counts?: Map<string, CalendarDayCount>;
  },
): CalendarDayTile[] {
  const todayIso = options.todayIso ?? todayInTimeZone(new Date(), options.timeZone);
  const tiles: CalendarDayTile[] = [];
  for (let index = 0; index < count; index += 1) {
    const date = addDaysToIso(startIso, index);
    const { year, month, day } = parseIsoDate(date);
    const noonUtc = new Date(Date.UTC(year, month - 1, day, 12));
    const weekdayLabel = new Intl.DateTimeFormat(options.locale, {
      weekday: 'short',
      timeZone: 'UTC',
    }).format(noonUtc);
    const dayNumber = new Intl.DateTimeFormat(options.locale, {
      day: 'numeric',
      timeZone: 'UTC',
    }).format(noonUtc);
    const counts = options.counts?.get(date);
    tiles.push({
      date,
      weekdayLabel,
      dayNumber,
      isWeekend: noonUtc.getUTCDay() === 0 || noonUtc.getUTCDay() === 6,
      isToday: date === todayIso,
      counts: {
        low: counts?.low ?? 0,
        medium: counts?.medium ?? 0,
        high: counts?.high ?? 0,
      },
    });
  }
  return tiles;
}

export function formatDayHeading(dateIso: string, locale: string): string {
  const { year, month, day } = parseIsoDate(dateIso);
  const noonUtc = new Date(Date.UTC(year, month - 1, day, 12));
  return new Intl.DateTimeFormat(locale, {
    weekday: 'long',
    month: 'short',
    day: 'numeric',
    timeZone: 'UTC',
  })
    .format(noonUtc)
    .toUpperCase();
}

export function formatLocalTime(
  instantIso: string,
  locale: string,
  timeZone: string,
): string {
  return new Intl.DateTimeFormat(locale, {
    hour: '2-digit',
    minute: '2-digit',
    hourCycle: 'h23',
    timeZone,
  }).format(new Date(instantIso));
}

export function groupEventsByDay(
  events: CalendarEvent[],
  timeZone: string,
  locale: string,
): EventDayGroup[] {
  const buckets = new Map<string, CalendarEvent[]>();
  for (const event of events) {
    const key = localDateKey(event.startsAtUtc, timeZone);
    const bucket = buckets.get(key);
    if (bucket) {
      bucket.push(event);
    } else {
      buckets.set(key, [event]);
    }
  }
  return [...buckets.keys()]
    .sort((left, right) => left.localeCompare(right))
    .map((date) => {
      const dayEvents = buckets.get(date) ?? [];
      dayEvents.sort(
        (left, right) =>
          new Date(left.startsAtUtc).getTime() - new Date(right.startsAtUtc).getTime(),
      );
      return { date, heading: formatDayHeading(date, locale), events: dayEvents };
    });
}
