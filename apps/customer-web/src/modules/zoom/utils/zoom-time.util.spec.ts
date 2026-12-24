import {
  endOfLocalWeek,
  formatStartsIn,
  formatZoomTime,
  isLocalDayBefore,
  localDayKey,
  splitDurationMinutes,
  startOfLocalDay,
  startOfLocalWeek,
  startsWithinHours,
} from './zoom-time.util';

describe('startOfLocalWeek', () => {
  it('returns the Monday of the current week', () => {
    const wednesday = new Date(2026, 11, 23, 15, 30);
    const monday = startOfLocalWeek(wednesday);
    expect(monday.getDay()).toBe(1);
    expect(monday.getDate()).toBe(21);
    expect(monday.getMonth()).toBe(11);
    expect(monday.getHours()).toBe(0);
  });

  it('keeps Sunday inside the week that started six days earlier', () => {
    const sunday = new Date(2026, 11, 27, 20, 0);
    const monday = startOfLocalWeek(sunday);
    expect(monday.getDate()).toBe(21);
  });

  it('crosses month boundaries', () => {
    const tuesday = new Date(2026, 11, 1, 10, 0);
    const monday = startOfLocalWeek(tuesday);
    expect(monday.getMonth()).toBe(10);
    expect(monday.getDate()).toBe(30);
  });

  it('crosses year boundaries', () => {
    const friday = new Date(2027, 0, 1, 9, 0);
    const monday = startOfLocalWeek(friday);
    expect(monday.getFullYear()).toBe(2026);
    expect(monday.getMonth()).toBe(11);
    expect(monday.getDate()).toBe(28);
  });
});

describe('endOfLocalWeek', () => {
  it('ends on Sunday at 23:59:59.999', () => {
    const wednesday = new Date(2026, 11, 23, 10, 0);
    const end = endOfLocalWeek(wednesday);
    expect(end.getDay()).toBe(0);
    expect(end.getDate()).toBe(27);
    expect(end.getHours()).toBe(23);
    expect(end.getMinutes()).toBe(59);
    expect(end.getSeconds()).toBe(59);
    expect(end.getMilliseconds()).toBe(999);
  });
});

describe('localDayKey and isLocalDayBefore', () => {
  it('formats a stable local day key', () => {
    expect(localDayKey(new Date(2026, 11, 5, 23, 59))).toBe('2026-12-5');
    expect(localDayKey(new Date(2026, 0, 1, 0, 0))).toBe('2026-1-1');
  });

  it('compares local days regardless of the time of day', () => {
    const today = new Date(2026, 11, 23, 22, 0);
    const earlierToday = new Date(2026, 11, 23, 1, 0);
    const yesterday = new Date(2026, 11, 22, 22, 0);
    expect(isLocalDayBefore(earlierToday, today)).toBeFalse();
    expect(isLocalDayBefore(yesterday, today)).toBeTrue();
  });
});

describe('formatZoomTime', () => {
  it('formats a localized time', () => {
    expect(formatZoomTime(new Date(2026, 11, 23, 9, 30), 'en-US')).toBe('09:30 AM');
    expect(formatZoomTime(new Date(2026, 11, 23, 18, 0), 'en-US')).toBe('06:00 PM');
  });
});

describe('splitDurationMinutes', () => {
  it('splits minutes into hours and minutes', () => {
    expect(splitDurationMinutes(90)).toEqual({ hours: 1, minutes: 30 });
    expect(splitDurationMinutes(60)).toEqual({ hours: 1, minutes: 0 });
    expect(splitDurationMinutes(45)).toEqual({ hours: 0, minutes: 45 });
  });

  it('clamps negative and zero durations', () => {
    expect(splitDurationMinutes(0)).toEqual({ hours: 0, minutes: 0 });
    expect(splitDurationMinutes(-30)).toEqual({ hours: 0, minutes: 0 });
  });
});

describe('formatStartsIn', () => {
  const now = new Date(2026, 11, 23, 10, 0, 0);

  it('formats days and hours beyond a day', () => {
    const target = new Date(2026, 11, 25, 15, 0, 0);
    expect(formatStartsIn(target, now)).toBe('2d 5h');
  });

  it('formats hours and minutes under a day', () => {
    const target = new Date(2026, 11, 23, 15, 12, 0);
    expect(formatStartsIn(target, now)).toBe('5h 12m');
  });

  it('formats minutes only under an hour', () => {
    const target = new Date(2026, 11, 23, 10, 42, 0);
    expect(formatStartsIn(target, now)).toBe('42m');
  });

  it('never shows a negative value', () => {
    const target = new Date(2026, 11, 23, 9, 0, 0);
    expect(formatStartsIn(target, now)).toBe('0m');
  });
});

describe('startsWithinHours', () => {
  const now = new Date(2026, 11, 23, 10, 0, 0);

  it('includes targets inside the window', () => {
    expect(startsWithinHours(new Date(2026, 11, 23, 10, 30, 0), now, 24)).toBeTrue();
    expect(startsWithinHours(new Date(2026, 11, 24, 9, 59, 0), now, 24)).toBeTrue();
  });

  it('excludes targets in the past or beyond the window', () => {
    expect(startsWithinHours(new Date(2026, 11, 23, 9, 0, 0), now, 24)).toBeFalse();
    expect(startsWithinHours(new Date(2026, 11, 24, 10, 1, 0), now, 24)).toBeFalse();
  });
});

describe('startOfLocalDay', () => {
  it('strips the time of day', () => {
    const day = startOfLocalDay(new Date(2026, 11, 23, 18, 45, 12, 500));
    expect(day.getDate()).toBe(23);
    expect(day.getHours()).toBe(0);
    expect(day.getMinutes()).toBe(0);
  });
});
