import { countdownMinuteBucket, formatCountdown } from './countdown.utils';

describe('countdown utils', () => {
  it('shows hours and minutes for long durations', () => {
    expect(formatCountdown((3 * 60 + 55) * 60_000)).toBe('3h 55m');
    expect(formatCountdown(60 * 60_000)).toBe('1h 0m');
  });

  it('shows minutes between one minute and one hour', () => {
    expect(formatCountdown(65_000)).toBe('1m');
    expect(formatCountdown(59 * 60_000)).toBe('59m');
  });

  it('shows seconds only under one minute', () => {
    expect(formatCountdown(59_000)).toBe('59s');
    expect(formatCountdown(1_000)).toBe('1s');
    expect(formatCountdown(0)).toBe('0s');
    expect(formatCountdown(-5_000)).toBe('0s');
  });

  it('buckets remaining time by minute for announcements', () => {
    expect(countdownMinuteBucket(0)).toBe(0);
    expect(countdownMinuteBucket(1_000)).toBe(1);
    expect(countdownMinuteBucket(60_000)).toBe(1);
    expect(countdownMinuteBucket(60_001)).toBe(2);
  });
});
