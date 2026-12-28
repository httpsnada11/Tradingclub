import {
  formatEventDateTime,
  formatEventTimeRange,
  resolveEventTimezone,
} from './event-timezone.util';

describe('customer event timezone formatting', () => {
  it('formats UTC instants in Asia/Dubai with visible label', () => {
    expect(formatEventDateTime('2026-12-30T11:00:00Z', 'Asia/Dubai', 'medium')).toBe(
      'Dec 30, 2026, 3:00 PM (Asia/Dubai)'
    );
    expect(formatEventTimeRange('2026-12-30T11:00:00Z', '2026-12-30T12:00:00Z', 'Asia/Dubai')).toBe(
      '12/30/26, 3:00 PM – 4:00 PM (Asia/Dubai)'
    );
  });

  it('formats UTC instants in UTC and falls back safely for invalid zones', () => {
    expect(formatEventDateTime('2026-12-30T11:00:00Z', 'UTC', 'medium')).toBe(
      'Dec 30, 2026, 11:00 AM (UTC)'
    );
    expect(resolveEventTimezone('')).toBe('UTC');
    expect(resolveEventTimezone('Not/A_Zone')).toBe('UTC');
    expect(formatEventTimeRange('2026-12-30T11:00:00Z', '2026-12-30T12:00:00Z', 'Not/A_Zone')).toBe(
      '12/30/26, 11:00 AM – 12:00 PM (UTC)'
    );
  });
});
