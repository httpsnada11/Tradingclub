import {
  formatEventDateTime,
  formatEventTimeRange,
  formatUtcDateTime,
  resolveEventTimezone,
  utcIsoToZonedDateTimeLocal,
  zonedDateTimeLocalToUtcIso,
} from './event-timezone.util';

describe('admin event timezone formatting', () => {
  it('formats UTC instants in Asia/Dubai with visible label', () => {
    expect(formatEventDateTime('2026-12-30T11:00:00Z', 'Asia/Dubai', 'short')).toBe(
      '12/30/26, 3:00 PM (Asia/Dubai)'
    );
    expect(formatEventDateTime('2026-12-30T11:00:00Z', 'Asia/Dubai', 'medium')).toBe(
      'Dec 30, 2026, 3:00 PM (Asia/Dubai)'
    );
    expect(formatEventTimeRange('2026-12-30T11:00:00Z', '2026-12-30T12:00:00Z', 'Asia/Dubai')).toBe(
      '12/30/26, 3:00 PM – 4:00 PM (Asia/Dubai)'
    );
  });

  it('formats UTC instants in UTC and handles invalid timezone safely', () => {
    expect(formatEventDateTime('2026-12-30T11:00:00Z', 'UTC', 'short')).toBe(
      '12/30/26, 11:00 AM (UTC)'
    );
    expect(formatUtcDateTime('2026-12-21T11:12:00Z')).toBe('12/21/26, 11:12 AM (UTC)');
    expect(resolveEventTimezone('Invalid/Zone')).toBe('UTC');
    expect(formatEventDateTime('2026-12-30T11:00:00Z', 'Invalid/Zone', 'short')).toBe(
      '12/30/26, 11:00 AM (UTC)'
    );
  });

  it('includes end date when a session crosses midnight in the event timezone', () => {
    expect(formatEventTimeRange('2026-12-30T23:30:00Z', '2026-12-31T01:00:00Z', 'UTC')).toBe(
      '12/30/26, 11:30 PM – 12/31/26, 1:00 AM (UTC)'
    );
    expect(formatEventTimeRange('2026-12-30T23:30:00Z', '2026-12-31T01:00:00Z', 'Asia/Dubai')).toBe(
      '12/31/26, 3:30 AM – 5:00 AM (Asia/Dubai)'
    );
  });

  it('converts datetime-local <-> UTC for Asia/Dubai (UTC+4)', () => {
    expect(zonedDateTimeLocalToUtcIso('2026-12-30T10:00', 'Asia/Dubai')).toBe(
      '2026-12-30T06:00:00Z'
    );
    expect(utcIsoToZonedDateTimeLocal('2026-12-30T06:00:00Z', 'Asia/Dubai')).toBe(
      '2026-12-30T10:00'
    );
    expect(utcIsoToZonedDateTimeLocal('2026-12-30T04:30:00Z', 'Asia/Dubai')).toBe(
      '2026-12-30T08:30'
    );
  });

  it('converts datetime-local <-> UTC for UTC including midnight', () => {
    expect(zonedDateTimeLocalToUtcIso('2026-12-30T10:00', 'UTC')).toBe('2026-12-30T10:00:00Z');
    expect(utcIsoToZonedDateTimeLocal('2026-12-30T10:00:00Z', 'UTC')).toBe('2026-12-30T10:00');
    expect(utcIsoToZonedDateTimeLocal('2026-12-30T00:00:00Z', 'UTC')).toBe('2026-12-30T00:00');
    expect(zonedDateTimeLocalToUtcIso('2026-12-30T00:00', 'UTC')).toBe('2026-12-30T00:00:00Z');
  });

  it('handles Europe/London winter (GMT), summer (BST), and DST transitions', () => {
    // Winter GMT (UTC+0)
    expect(zonedDateTimeLocalToUtcIso('2026-01-15T10:00', 'Europe/London')).toBe(
      '2026-01-15T10:00:00Z'
    );
    expect(utcIsoToZonedDateTimeLocal('2026-01-15T10:00:00Z', 'Europe/London')).toBe(
      '2026-01-15T10:00'
    );

    // Summer BST (UTC+1)
    expect(zonedDateTimeLocalToUtcIso('2026-07-15T10:00', 'Europe/London')).toBe(
      '2026-07-15T09:00:00Z'
    );
    expect(utcIsoToZonedDateTimeLocal('2026-07-15T09:00:00Z', 'Europe/London')).toBe(
      '2026-07-15T10:00'
    );

    // Spring-forward: 2026-03-29 jumps from 01:00 GMT to 02:00 BST
    expect(zonedDateTimeLocalToUtcIso('2026-03-29T00:59', 'Europe/London')).toBe(
      '2026-03-29T00:59:00Z'
    );
    expect(zonedDateTimeLocalToUtcIso('2026-03-29T01:30', 'Europe/London')).toBeNull();
    expect(zonedDateTimeLocalToUtcIso('2026-03-29T02:00', 'Europe/London')).toBe(
      '2026-03-29T01:00:00Z'
    );
    expect(utcIsoToZonedDateTimeLocal('2026-03-29T01:00:00Z', 'Europe/London')).toBe(
      '2026-03-29T02:00'
    );

    // Fall-back: 2026-10-25 repeats 01:00-01:59 (BST then GMT)
    expect(zonedDateTimeLocalToUtcIso('2026-10-25T00:59', 'Europe/London')).toBe(
      '2026-10-24T23:59:00Z'
    );
    expect(zonedDateTimeLocalToUtcIso('2026-10-25T01:30', 'Europe/London')).toBe(
      '2026-10-25T00:30:00Z'
    );
    expect(zonedDateTimeLocalToUtcIso('2026-10-25T02:00', 'Europe/London')).toBe(
      '2026-10-25T02:00:00Z'
    );
    expect(utcIsoToZonedDateTimeLocal('2026-10-25T01:30:00Z', 'Europe/London')).toBe(
      '2026-10-25T01:30'
    );
  });

  it('rejects malformed or invalid calendar date-time inputs', () => {
    expect(zonedDateTimeLocalToUtcIso('', 'UTC')).toBeNull();
    expect(zonedDateTimeLocalToUtcIso('2026-02-30T10:00', 'UTC')).toBeNull();
    expect(zonedDateTimeLocalToUtcIso('not-a-date', 'UTC')).toBeNull();
  });
});
