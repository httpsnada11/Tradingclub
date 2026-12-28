import { MARKET_SESSIONS, MarketSessionConfig } from './market-clock.constants';

const DAY_MS = 86_400_000;
const WEEKDAY_INDEX: Readonly<Record<string, number>> = {
  Sun: 0,
  Mon: 1,
  Tue: 2,
  Wed: 3,
  Thu: 4,
  Fri: 5,
  Sat: 6,
};

export type MarketSessionStatus = 'open' | 'closed' | 'weekend';

export interface MarketSessionState extends MarketSessionConfig {
  readonly localTime: string;
  readonly localWeekday: number;
  readonly status: MarketSessionStatus;
  readonly opensAt: Date | null;
  readonly closesAt: Date | null;
  readonly isNext: boolean;
  readonly hourAngle: number;
  readonly minuteAngle: number;
}

interface ZonedParts {
  year: number;
  month: number;
  day: number;
  hour: number;
  minute: number;
  second: number;
  weekday: number;
}

const formatterCache = new Map<string, Intl.DateTimeFormat>();

export function buildMarketSessionStates(
  now: Date,
  sessions: readonly MarketSessionConfig[] = MARKET_SESSIONS,
): MarketSessionState[] {
  const nowMs = now.getTime();
  const states = sessions.map((session) => {
    const local = zonedParts(now, session.timeZone);
    const todayUtc = Date.UTC(local.year, local.month - 1, local.day);
    let opensAt: Date | null = null;
    let closesAt: Date | null = null;
    let openNow = false;
    let nextOpenWeekday: number | null = null;

    for (let dayOffset = 0; dayOffset <= 8; dayOffset += 1) {
      const candidate = new Date(todayUtc + dayOffset * DAY_MS);
      const weekday = candidate.getUTCDay();
      if (weekday === 0 || weekday === 6) continue;

      const open = zonedTimeToUtc(
        candidate.getUTCFullYear(),
        candidate.getUTCMonth() + 1,
        candidate.getUTCDate(),
        session.openHour,
        session.timeZone,
      );
      const close = zonedTimeToUtc(
        candidate.getUTCFullYear(),
        candidate.getUTCMonth() + 1,
        candidate.getUTCDate(),
        session.closeHour,
        session.timeZone,
      );

      if (nowMs >= open.getTime() && nowMs < close.getTime()) {
        opensAt = open;
        closesAt = close;
        openNow = true;
        nextOpenWeekday = weekday;
        break;
      }

      if (open.getTime() > nowMs) {
        opensAt = open;
        closesAt = close;
        nextOpenWeekday = weekday;
        break;
      }
    }

    const weekend =
      !openNow && nextOpenWeekday === 1 && local.weekday !== 1;

    return {
      ...session,
      localTime: `${pad(local.hour)}:${pad(local.minute)}`,
      localWeekday: local.weekday,
      status: openNow ? 'open' : weekend ? 'weekend' : 'closed',
      opensAt,
      closesAt,
      isNext: false,
      hourAngle: (local.hour % 12) * 30 + local.minute * 0.5,
      minuteAngle: local.minute * 6,
    } satisfies MarketSessionState;
  });

  let nextIndex = -1;
  let nextOpenMs = Number.POSITIVE_INFINITY;
  states.forEach((state, index) => {
    if (state.status === 'open' || !state.opensAt) return;
    const openMs = state.opensAt.getTime();
    if (openMs < nextOpenMs) {
      nextOpenMs = openMs;
      nextIndex = index;
    }
  });

  return states.map((state, index) => ({ ...state, isNext: index === nextIndex }));
}

export function durationParts(milliseconds: number): { hours: number; minutes: number } {
  const totalMinutes = Math.max(0, Math.ceil(milliseconds / 60_000));
  return {
    hours: Math.floor(totalMinutes / 60),
    minutes: totalMinutes % 60,
  };
}

export function formatShortDuration(milliseconds: number): string {
  const { hours, minutes } = durationParts(milliseconds);
  return `${hours}h ${minutes}m`;
}

function zonedParts(date: Date, timeZone: string): ZonedParts {
  let formatter = formatterCache.get(timeZone);
  if (!formatter) {
    formatter = new Intl.DateTimeFormat('en-US', {
      timeZone,
      year: 'numeric',
      month: '2-digit',
      day: '2-digit',
      weekday: 'short',
      hour: '2-digit',
      minute: '2-digit',
      second: '2-digit',
      hourCycle: 'h23',
    });
    formatterCache.set(timeZone, formatter);
  }

  const values: Record<string, string> = {};
  for (const part of formatter.formatToParts(date)) {
    if (part.type !== 'literal') values[part.type] = part.value;
  }

  return {
    year: Number(values['year']),
    month: Number(values['month']),
    day: Number(values['day']),
    hour: Number(values['hour']),
    minute: Number(values['minute']),
    second: Number(values['second']),
    weekday: WEEKDAY_INDEX[values['weekday']] ?? 0,
  };
}

function zonedTimeToUtc(
  year: number,
  month: number,
  day: number,
  hour: number,
  timeZone: string,
): Date {
  const utcGuess = Date.UTC(year, month - 1, day, hour, 0, 0, 0);
  let candidate = new Date(utcGuess);

  for (let attempt = 0; attempt < 2; attempt += 1) {
    candidate = new Date(utcGuess - timeZoneOffsetMs(candidate, timeZone));
  }

  return candidate;
}

function timeZoneOffsetMs(date: Date, timeZone: string): number {
  const parts = zonedParts(date, timeZone);
  const asUtc = Date.UTC(
    parts.year,
    parts.month - 1,
    parts.day,
    parts.hour,
    parts.minute,
    parts.second,
  );
  const wholeSecondMs = date.getTime() - (date.getTime() % 1000);
  return asUtc - wholeSecondMs;
}

function pad(value: number): string {
  return String(value).padStart(2, '0');
}
