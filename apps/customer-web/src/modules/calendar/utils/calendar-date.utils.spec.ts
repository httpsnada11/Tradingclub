import {
  addDaysToIso,
  formatDayHeading,
  formatLocalTime,
  generateDateStrip,
  localDateKey,
  localDayRangeToUtc,
  todayInTimeZone,
} from './calendar-date.utils';

describe('calendar date utils', () => {
  it('adds days across month and year boundaries', () => {
    expect(addDaysToIso('2025-12-31', 1)).toBe('2026-01-01');
    expect(addDaysToIso('2026-03-01', -1)).toBe('2026-02-28');
    expect(addDaysToIso('2028-02-28', 1)).toBe('2028-02-29');
  });

  it('generates tiles whose weekday labels match the civil date', () => {
    const tiles = generateDateStrip('2025-12-29', 7, {
      locale: 'en-US',
      timeZone: 'UTC',
      todayIso: '2025-12-31',
    });

    expect(tiles.map((tile) => tile.date)).toEqual([
      '2025-12-29',
      '2025-12-30',
      '2025-12-31',
      '2026-01-01',
      '2026-01-02',
      '2026-01-03',
      '2026-01-04',
    ]);
    expect(tiles.map((tile) => tile.weekdayLabel)).toEqual([
      'Mon',
      'Tue',
      'Wed',
      'Thu',
      'Fri',
      'Sat',
      'Sun',
    ]);
    expect(tiles[2].isToday).toBeTrue();
    expect(tiles[5].isWeekend).toBeTrue();
    expect(tiles[6].isWeekend).toBeTrue();
  });

  it('derives the local date in a time zone across midnight', () => {
    expect(localDateKey('2026-01-01T23:30:00.000Z', 'Asia/Tokyo')).toBe('2026-01-02');
    expect(localDateKey('2026-01-01T00:30:00.000Z', 'America/New_York')).toBe('2025-12-31');
    expect(todayInTimeZone(new Date('2026-01-01T23:30:00.000Z'), 'Asia/Tokyo')).toBe(
      '2026-01-02',
    );
  });

  it('converts a local day range to UTC instants', () => {
    const range = localDayRangeToUtc('2026-01-01', '2026-01-01', 'America/New_York');
    expect(range.from).toBe('2026-01-01T05:00:00.000Z');
    expect(range.to).toBe('2026-01-02T04:59:59.999Z');
  });

  it('formats headings and local times with the given locale', () => {
    expect(formatDayHeading('2025-12-29', 'en-US')).toBe('MONDAY, DEC 29');
    expect(formatLocalTime('2026-01-01T13:05:00.000Z', 'en-US', 'UTC')).toBe('13:05');
  });
});
