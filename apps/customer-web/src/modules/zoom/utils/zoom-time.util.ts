export function startOfLocalDay(date: Date): Date {
  return new Date(date.getFullYear(), date.getMonth(), date.getDate());
}

export function addLocalDays(date: Date, days: number): Date {
  const result = new Date(date);
  result.setDate(result.getDate() + days);
  return result;
}

export function startOfLocalWeek(date: Date): Date {
  const day = startOfLocalDay(date);
  const shift = (day.getDay() + 6) % 7;
  return addLocalDays(day, -shift);
}

export function endOfLocalWeek(date: Date): Date {
  const start = startOfLocalWeek(date);
  return new Date(
    start.getFullYear(),
    start.getMonth(),
    start.getDate() + 6,
    23,
    59,
    59,
    999,
  );
}

export function localDayKey(date: Date): string {
  return `${date.getFullYear()}-${date.getMonth() + 1}-${date.getDate()}`;
}

export function isLocalDayBefore(day: Date, reference: Date): boolean {
  return startOfLocalDay(day).getTime() < startOfLocalDay(reference).getTime();
}

export function formatZoomTime(value: Date, locale: string): string {
  return new Intl.DateTimeFormat(locale, {
    hour: '2-digit',
    minute: '2-digit',
  }).format(value);
}

export function formatZoomWeekdayShort(value: Date, locale: string): string {
  return new Intl.DateTimeFormat(locale, { weekday: 'short' }).format(value);
}

export function formatZoomDayNumber(value: Date): number {
  return value.getDate();
}

export function formatZoomLongDay(value: Date, locale: string): string {
  return new Intl.DateTimeFormat(locale, {
    weekday: 'long',
    month: 'long',
    day: 'numeric',
  }).format(value);
}

export function formatZoomShortDay(value: Date, locale: string): string {
  return new Intl.DateTimeFormat(locale, {
    month: 'short',
    day: 'numeric',
  }).format(value);
}

export function splitDurationMinutes(totalMinutes: number): {
  hours: number;
  minutes: number;
} {
  const safe = Math.max(0, Math.round(totalMinutes));
  return { hours: Math.floor(safe / 60), minutes: safe % 60 };
}

export function formatStartsIn(target: Date, now: Date): string {
  const seconds = Math.max(0, Math.floor((target.getTime() - now.getTime()) / 1000));
  const days = Math.floor(seconds / 86400);
  const hours = Math.floor((seconds % 86400) / 3600);
  const minutes = Math.floor((seconds % 3600) / 60);

  if (days > 0) {
    return `${days}d ${hours}h`;
  }

  if (hours > 0) {
    return `${hours}h ${minutes}m`;
  }

  return `${minutes}m`;
}

export function startsWithinHours(target: Date, now: Date, hours: number): boolean {
  const diff = target.getTime() - now.getTime();
  return diff > 0 && diff <= hours * 3_600_000;
}
