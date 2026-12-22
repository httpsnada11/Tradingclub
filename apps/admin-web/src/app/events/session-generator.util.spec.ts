import {
  generateEqualSessions,
  validateSessionDrafts,
} from './session-generator.util';

describe('session-generator.util', () => {
  it('divides an equal duration cleanly (10:00 AM - 1:00 PM / 3)', () => {
    const result = generateEqualSessions('2026-12-30T10:00:00Z', '2026-12-30T13:00:00Z', 3);

    expect(result.error).toBeNull();
    expect(result.totalMinutes).toBe(180);
    expect(result.sessions.map((s) => [s.title, s.startsAtUtc, s.endsAtUtc, s.durationMinutes])).toEqual([
      ['Session 1', '2026-12-30T10:00:00Z', '2026-12-30T11:00:00Z', 60],
      ['Session 2', '2026-12-30T11:00:00Z', '2026-12-30T12:00:00Z', 60],
      ['Session 3', '2026-12-30T12:00:00Z', '2026-12-30T13:00:00Z', 60],
    ]);
  });

  it('distributes uneven remainder minutes evenly across leading sessions (60 / 7)', () => {
    const result = generateEqualSessions('2026-12-30T10:00:00Z', '2026-12-30T11:00:00Z', 7);

    expect(result.error).toBeNull();
    expect(result.totalMinutes).toBe(60);
    expect(result.sessions.map((s) => s.durationMinutes)).toEqual([9, 9, 9, 9, 8, 8, 8]);
    expect(result.sessions[0].startsAtUtc).toBe('2026-12-30T10:00:00Z');
    expect(result.sessions[6].endsAtUtc).toBe('2026-12-30T11:00:00Z');
  });

  it('handles multi-day and DST boundary events accurately in UTC', () => {
    const result = generateEqualSessions('2026-03-28T23:00:00Z', '2026-03-30T23:00:00Z', 2);

    expect(result.error).toBeNull();
    expect(result.totalMinutes).toBe(2880);
    expect(result.sessions[0].startsAtUtc).toBe('2026-03-28T23:00:00Z');
    expect(result.sessions[0].endsAtUtc).toBe('2026-03-29T23:00:00Z');
    expect(result.sessions[1].startsAtUtc).toBe('2026-03-29T23:00:00Z');
    expect(result.sessions[1].endsAtUtc).toBe('2026-03-30T23:00:00Z');
  });

  it('rejects invalid counts, invalid ranges, and insufficient duration', () => {
    expect(generateEqualSessions('2026-12-30T10:00:00Z', '2026-12-30T11:00:00Z', 0).error).toBeTruthy();
    expect(generateEqualSessions('2026-12-30T10:00:00Z', '2026-12-30T11:00:00Z', 21).error).toBeTruthy();
    expect(generateEqualSessions('2026-12-30T10:00:00Z', '2026-12-30T11:00:00Z', 2.5).error).toBeTruthy();
    expect(generateEqualSessions('2026-12-30T11:00:00Z', '2026-12-30T10:00:00Z', 2).error).toBeTruthy();
    expect(generateEqualSessions('2026-12-30T10:00:00Z', '2026-12-30T10:02:00Z', 3).error).toContain('at least 3 minute');
  });

  it('validates edited session drafts for overlaps, boundaries, UTC, and empty title', () => {
    const valid = generateEqualSessions('2026-12-30T10:00:00Z', '2026-12-30T12:00:00Z', 2).sessions;
    expect(validateSessionDrafts(valid, '2026-12-30T10:00:00Z', '2026-12-30T12:00:00Z')).toBeNull();

    const emptyTitle = [{ ...valid[0], title: '  ' }, valid[1]];
    expect(validateSessionDrafts(emptyTitle, '2026-12-30T10:00:00Z', '2026-12-30T12:00:00Z')).toContain('title');

    const overlapping = [
      { ...valid[0], endsAtUtc: '2026-12-30T11:15:00Z' },
      valid[1],
    ];
    expect(validateSessionDrafts(overlapping, '2026-12-30T10:00:00Z', '2026-12-30T12:00:00Z')).toContain('overlap');

    const outOfRange = [valid[0], { ...valid[1], endsAtUtc: '2026-12-30T12:30:00Z' }];
    expect(validateSessionDrafts(outOfRange, '2026-12-30T10:00:00Z', '2026-12-30T12:00:00Z')).toContain('event time window');

    const nonUtc = [{ ...valid[0], startsAtUtc: '2026-12-30T10:00:00' }, valid[1]];
    expect(validateSessionDrafts(nonUtc, '2026-12-30T10:00:00Z', '2026-12-30T12:00:00Z')).toContain('UTC');
  });
});
