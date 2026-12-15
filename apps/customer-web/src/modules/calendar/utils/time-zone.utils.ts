const TIME_ZONE_STORAGE_KEY = 'tc.calendar.timeZone';

export function isValidTimeZone(timeZone: string): boolean {
  try {
    new Intl.DateTimeFormat('en-US', { timeZone });
    return true;
  } catch {
    return false;
  }
}

export function resolveUserTimeZone(): string {
  try {
    const stored = localStorage.getItem(TIME_ZONE_STORAGE_KEY);
    if (stored && isValidTimeZone(stored)) {
      return stored;
    }
  } catch {
    // Storage can be unavailable; fall back to the browser zone.
  }

  try {
    const resolved = Intl.DateTimeFormat().resolvedOptions().timeZone;
    if (resolved && isValidTimeZone(resolved)) {
      return resolved;
    }
  } catch {
    // Ignore and fall back to UTC.
  }

  return 'UTC';
}
