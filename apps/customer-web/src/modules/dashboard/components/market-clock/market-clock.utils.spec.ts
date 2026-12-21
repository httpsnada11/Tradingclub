import {
  MarketSessionState,
  buildMarketSessionStates,
  durationParts,
  formatShortDuration,
} from './market-clock.utils';

function byId(states: MarketSessionState[], id: string): MarketSessionState {
  const state = states.find((item) => item.id === id);
  if (!state) throw new Error(`Missing session ${id}`);
  return state;
}

function nextIds(states: MarketSessionState[]): string[] {
  return states.filter((state) => state.isNext).map((state) => state.id);
}

describe('buildMarketSessionStates', () => {
  it('marks an open session and gives Next to the soonest closed session', () => {
    const states = buildMarketSessionStates(new Date('2026-01-05T12:00:00Z'));

    expect(byId(states, 'london').status).toBe('open');
    expect(byId(states, 'london').localTime).toBe('12:00');
    expect(byId(states, 'london').closesAt?.toISOString()).toBe('2026-01-05T17:00:00.000Z');
    expect(byId(states, 'new-york').status).toBe('closed');
    expect(byId(states, 'new-york').opensAt?.toISOString()).toBe('2026-01-05T13:00:00.000Z');
    expect(nextIds(states)).toEqual(['new-york']);
  });

  it('marks a closed session before its local open time', () => {
    const states = buildMarketSessionStates(new Date('2026-01-05T07:00:00Z'));

    expect(byId(states, 'london').status).toBe('closed');
    expect(byId(states, 'london').opensAt?.toISOString()).toBe('2026-01-05T08:00:00.000Z');
    expect(nextIds(states)).toEqual(['london']);
  });

  it('marks weekend sessions and Next goes to the city that opens first', () => {
    const states = buildMarketSessionStates(new Date('2026-01-10T12:00:00Z'));

    expect(states.every((state) => state.status === 'weekend')).toBeTrue();
    expect(byId(states, 'sydney').opensAt?.toISOString()).toBe('2026-01-11T21:00:00.000Z');
    expect(nextIds(states)).toEqual(['sydney']);
  });

  it('treats Friday after close as weekend', () => {
    const states = buildMarketSessionStates(new Date('2026-01-09T22:00:00Z'));

    expect(byId(states, 'new-york').status).toBe('weekend');
    expect(byId(states, 'new-york').opensAt?.toISOString()).toBe('2026-01-12T13:00:00.000Z');
    expect(byId(states, 'london').status).toBe('weekend');
    expect(states.filter((state) => state.isNext).length).toBe(1);
  });

  it('handles London daylight saving in July and December', () => {
    const july = byId(
      buildMarketSessionStates(new Date('2026-07-01T12:00:00Z')),
      'london',
    );
    const december = byId(
      buildMarketSessionStates(new Date('2026-12-01T12:00:00Z')),
      'london',
    );

    expect(july.localTime).toBe('13:00');
    expect(july.closesAt?.toISOString()).toBe('2026-07-01T16:00:00.000Z');
    expect(december.localTime).toBe('12:00');
    expect(december.closesAt?.toISOString()).toBe('2026-12-01T17:00:00.000Z');
  });

  it('handles Sydney daylight saving in December and standard time in July', () => {
    const december = byId(
      buildMarketSessionStates(new Date('2026-12-01T12:00:00Z')),
      'sydney',
    );
    const july = byId(
      buildMarketSessionStates(new Date('2026-07-01T12:00:00Z')),
      'sydney',
    );

    expect(december.opensAt?.toISOString()).toBe('2026-12-01T21:00:00.000Z');
    expect(july.opensAt?.toISOString()).toBe('2026-07-01T22:00:00.000Z');
  });

  it('uses exact open and close boundaries', () => {
    const atOpen = byId(
      buildMarketSessionStates(new Date('2026-01-05T08:00:00Z')),
      'london',
    );
    const atClose = byId(
      buildMarketSessionStates(new Date('2026-01-05T17:00:00Z')),
      'london',
    );

    expect(atOpen.status).toBe('open');
    expect(atClose.status).toBe('closed');
    expect(atClose.opensAt?.toISOString()).toBe('2026-01-06T08:00:00.000Z');
  });

  it('handles a Sydney session that crosses midnight UTC', () => {
    const sydney = byId(
      buildMarketSessionStates(new Date('2026-01-05T23:00:00Z')),
      'sydney',
    );

    expect(sydney.localWeekday).toBe(2);
    expect(sydney.localTime).toBe('10:00');
    expect(sydney.status).toBe('open');
    expect(sydney.closesAt?.toISOString()).toBe('2026-01-06T06:00:00.000Z');
  });
});

describe('duration helpers', () => {
  it('rounds partial minutes up and formats short durations', () => {
    expect(durationParts(7 * 3_600_000 + 15 * 60_000 + 30_000)).toEqual({
      hours: 7,
      minutes: 16,
    });
    expect(formatShortDuration(11 * 3_600_000 + 16 * 60_000)).toBe('11h 16m');
  });
});
