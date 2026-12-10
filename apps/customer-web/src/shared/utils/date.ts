export function formatLongDate(value: string, locale = 'en-US'): string {
  const date = parseDateOnly(value);
  if (!date) {
    return value;
  }

  return new Intl.DateTimeFormat(locale, {
    weekday: 'long',
    month: 'long',
    day: 'numeric',
    year: 'numeric',
  }).format(date);
}

export interface DateBlock {
  weekday: string;
  day: string;
  month: string;
}

export function formatDateBlock(value: string, locale = 'en'): DateBlock {
  const date = parseDateOnly(value);
  if (!date) {
    return { weekday: '', day: value, month: '' };
  }

  return {
    weekday: new Intl.DateTimeFormat(locale, { weekday: 'short' }).format(date),
    day: new Intl.DateTimeFormat(locale, { day: '2-digit' }).format(date),
    month: new Intl.DateTimeFormat(locale, { month: 'short' }).format(date),
  };
}

export function formatClock(value: string, locale = 'en'): string {
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) {
    return value;
  }

  return new Intl.DateTimeFormat(locale, {
    hour: '2-digit',
    minute: '2-digit',
    hour12: false,
  }).format(date);
}

export function formatTimeOfDay(value: string, locale = 'en'): string {
  const [hours, minutes] = value.split(':').map(Number);
  if (Number.isNaN(hours)) {
    return value;
  }

  const date = new Date();
  date.setHours(hours, minutes || 0, 0, 0);

  return new Intl.DateTimeFormat(locale, {
    hour: '2-digit',
    minute: '2-digit',
    hour12: false,
  }).format(date);
}

function parseDateOnly(value: string): Date | null {
  const [year, month, day] = value.split('-').map(Number);
  if (!year || !month || !day) {
    return null;
  }

  return new Date(year, month - 1, day);
}
