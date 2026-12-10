const MINUTE = 60_000;
const HOUR = 60 * MINUTE;
const DAY = 24 * HOUR;

const formatters = new Map<string, Intl.RelativeTimeFormat>();

function formatter(locale: string): Intl.RelativeTimeFormat {
  let instance = formatters.get(locale);
  if (!instance) {
    instance = new Intl.RelativeTimeFormat(locale, { numeric: 'auto' });
    formatters.set(locale, instance);
  }
  return instance;
}

/**
 * Formats an ISO timestamp as a short relative label such as
 * "in 1 hour" or "5 minutes ago", localized with the active language.
 */
export function formatRelativeTime(
  value: string | Date,
  now: Date = new Date(),
  locale = 'en',
): string {
  const date = value instanceof Date ? value : new Date(value);
  if (Number.isNaN(date.getTime())) {
    return '';
  }

  const relative = formatter(locale);
  const diff = date.getTime() - now.getTime();
  const magnitude = Math.abs(diff);

  if (magnitude < 45_000) {
    return relative.format(0, 'second');
  }

  if (magnitude < HOUR) {
    return relative.format(Math.round(diff / MINUTE), 'minute');
  }

  if (magnitude < DAY) {
    return relative.format(Math.round(diff / HOUR), 'hour');
  }

  return relative.format(Math.round(diff / DAY), 'day');
}
