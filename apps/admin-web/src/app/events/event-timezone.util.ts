export type EventDateStyle = 'short' | 'medium';

export function resolveEventTimezone(timezone: string | null | undefined): string {
  const candidate = timezone?.trim();
  if (!candidate) return 'UTC';

  try {
    new Intl.DateTimeFormat('en-US', { timeZone: candidate });
    return candidate;
  } catch {
    return 'UTC';
  }
}

export function formatEventDateTime(
  utcIso: string | null | undefined,
  timezone: string | null | undefined,
  style: EventDateStyle = 'medium'
): string {
  const date = parseValidDate(utcIso);
  if (!date) return '—';

  const resolvedTz = resolveEventTimezone(timezone);
  const formatted = new Intl.DateTimeFormat('en-US', {
    timeZone: resolvedTz,
    dateStyle: style,
    timeStyle: 'short',
  }).format(date);

  return `${formatted} (${resolvedTz})`;
}

export function formatEventTimeRange(
  startUtcIso: string | null | undefined,
  endUtcIso: string | null | undefined,
  timezone: string | null | undefined
): string {
  const start = parseValidDate(startUtcIso);
  if (!start) return '—';

  const resolvedTz = resolveEventTimezone(timezone);
  const end = parseValidDate(endUtcIso);
  if (!end) {
    return formatEventDateTime(startUtcIso, resolvedTz, 'short');
  }

  const dateOnlyFormatter = new Intl.DateTimeFormat('en-US', {
    timeZone: resolvedTz,
    dateStyle: 'short',
  });
  const dateTimeFormatter = new Intl.DateTimeFormat('en-US', {
    timeZone: resolvedTz,
    dateStyle: 'short',
    timeStyle: 'short',
  });
  const timeOnlyFormatter = new Intl.DateTimeFormat('en-US', {
    timeZone: resolvedTz,
    timeStyle: 'short',
  });

  const startText = dateTimeFormatter.format(start);
  const sameDay = dateOnlyFormatter.format(start) === dateOnlyFormatter.format(end);
  const endText = sameDay ? timeOnlyFormatter.format(end) : dateTimeFormatter.format(end);

  return `${startText} – ${endText} (${resolvedTz})`;
}

export function formatUtcDateTime(
  utcIso: string | null | undefined,
  style: EventDateStyle = 'short'
): string {
  return formatEventDateTime(utcIso, 'UTC', style);
}

interface ZonedParts {
  year: number;
  month: number;
  day: number;
  hour: number;
  minute: number;
  second: number;
}

const LOCAL_DATE_TIME_PATTERN = /^(\d{4})-(\d{2})-(\d{2})T(\d{2}):(\d{2})(?::(\d{2}))?$/;

export function utcIsoToZonedDateTimeLocal(
  utcIso: string | null | undefined,
  timezone: string | null | undefined
): string {
  const date = parseValidDate(utcIso);
  if (!date) return '';

  const resolvedTz = resolveEventTimezone(timezone);
  const parts = getZonedParts(date.getTime(), resolvedTz);
  return `${pad4(parts.year)}-${pad2(parts.month)}-${pad2(parts.day)}T${pad2(parts.hour)}:${pad2(parts.minute)}`;
}

export function zonedDateTimeLocalToUtcIso(
  localValue: string | null | undefined,
  timezone: string | null | undefined
): string | null {
  const target = parseLocalDateTime(localValue);
  if (!target) return null;

  const resolvedTz = resolveEventTimezone(timezone);
  const targetUtcMs = Date.UTC(
    target.year,
    target.month - 1,
    target.day,
    target.hour,
    target.minute,
    target.second
  );

  // Probe ±24h offsets so transitions (including DST fall-back and spring-forward)
  // are resolved exactly. Probing pre-transition first chooses the first occurrence
  // for ambiguous fall-back times; non-existent spring-forward times return null.
  const dayMs = 86_400_000;
  const candidateOffsets = [
    getTimezoneOffsetMs(targetUtcMs - dayMs, resolvedTz),
    getTimezoneOffsetMs(targetUtcMs + dayMs, resolvedTz),
  ].filter((offset, index, list) => list.indexOf(offset) === index);

  for (const offset of candidateOffsets) {
    const candidateMs = targetUtcMs - offset;
    const actual = getZonedParts(candidateMs, resolvedTz);
    if (
      actual.year === target.year &&
      actual.month === target.month &&
      actual.day === target.day &&
      actual.hour === target.hour &&
      actual.minute === target.minute &&
      actual.second === target.second
    ) {
      return new Date(candidateMs).toISOString().replace(/\.\d{3}Z$/, 'Z');
    }
  }

  return null;
}

function getTimezoneOffsetMs(utcMs: number, timezone: string): number {
  const parts = getZonedParts(utcMs, timezone);
  const asUtcMs = Date.UTC(
    parts.year,
    parts.month - 1,
    parts.day,
    parts.hour,
    parts.minute,
    parts.second
  );
  return asUtcMs - utcMs;
}

function getZonedParts(utcMs: number, timezone: string): ZonedParts {
  const formatter = new Intl.DateTimeFormat('en-US', {
    timeZone: timezone,
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
    second: '2-digit',
    hourCycle: 'h23',
  });

  const map: Record<string, number> = {};
  for (const part of formatter.formatToParts(new Date(utcMs))) {
    if (
      part.type === 'year' ||
      part.type === 'month' ||
      part.type === 'day' ||
      part.type === 'hour' ||
      part.type === 'minute' ||
      part.type === 'second'
    ) {
      map[part.type] = Number(part.value);
    }
  }

  return {
    year: map['year'],
    month: map['month'],
    day: map['day'],
    hour: map['hour'],
    minute: map['minute'],
    second: map['second'],
  };
}

function parseLocalDateTime(value: string | null | undefined): ZonedParts | null {
  if (!value) return null;
  const match = LOCAL_DATE_TIME_PATTERN.exec(value.trim());
  if (!match) return null;

  const year = Number(match[1]);
  const month = Number(match[2]);
  const day = Number(match[3]);
  const hour = Number(match[4]);
  const minute = Number(match[5]);
  const second = match[6] ? Number(match[6]) : 0;

  const check = new Date(Date.UTC(year, month - 1, day, hour, minute, second));
  if (
    check.getUTCFullYear() !== year ||
    check.getUTCMonth() !== month - 1 ||
    check.getUTCDate() !== day ||
    check.getUTCHours() !== hour ||
    check.getUTCMinutes() !== minute ||
    check.getUTCSeconds() !== second
  ) {
    return null;
  }

  return { year, month, day, hour, minute, second };
}

function pad2(value: number): string {
  return String(value).padStart(2, '0');
}

function pad4(value: number): string {
  return String(value).padStart(4, '0');
}

function parseValidDate(iso: string | null | undefined): Date | null {
  if (!iso) return null;
  const date = new Date(iso);
  return Number.isNaN(date.getTime()) ? null : date;
}
