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

function parseValidDate(iso: string | null | undefined): Date | null {
  if (!iso) return null;
  const date = new Date(iso);
  return Number.isNaN(date.getTime()) ? null : date;
}
