export const MIN_GENERATED_SESSIONS = 1;
export const MAX_GENERATED_SESSIONS = 20;

export interface GeneratedSessionDraft {
  title: string;
  startsAtUtc: string;
  endsAtUtc: string;
  durationMinutes: number;
  sortOrder: number;
}

export interface SessionGenerationResult {
  sessions: GeneratedSessionDraft[];
  totalMinutes: number;
  error: string | null;
}

export function generateEqualSessions(
  eventStartsAtUtc: string,
  eventEndsAtUtc: string,
  rawCount: number
): SessionGenerationResult {
  const count = Number(rawCount);
  if (!Number.isInteger(count) || count < MIN_GENERATED_SESSIONS || count > MAX_GENERATED_SESSIONS) {
    return {
      sessions: [],
      totalMinutes: 0,
      error: `Total sessions must be a whole number between ${MIN_GENERATED_SESSIONS} and ${MAX_GENERATED_SESSIONS}.`,
    };
  }

  const startMs = Date.parse(eventStartsAtUtc);
  const endMs = Date.parse(eventEndsAtUtc);
  if (Number.isNaN(startMs) || Number.isNaN(endMs) || endMs <= startMs) {
    return {
      sessions: [],
      totalMinutes: 0,
      error: 'Event start and end times must be valid with end after start.',
    };
  }

  const totalMinutes = Math.floor((endMs - startMs) / 60_000);
  if (totalMinutes < count) {
    return {
      sessions: [],
      totalMinutes,
      error: `Event duration (${totalMinutes} min) must be at least ${count} minute(s) to create ${count} session(s).`,
    };
  }

  const baseMinutes = Math.floor(totalMinutes / count);
  const remainderMinutes = totalMinutes % count;
  const sessions: GeneratedSessionDraft[] = [];
  let cursorMs = startMs;

  for (let i = 0; i < count; i++) {
    const isLast = i === count - 1;
    const allocatedMinutes = baseMinutes + (i < remainderMinutes ? 1 : 0);
    const nextMs = isLast ? endMs : cursorMs + allocatedMinutes * 60_000;
    const durationMinutes = Math.round((nextMs - cursorMs) / 60_000);

    sessions.push({
      title: `Session ${i + 1}`,
      startsAtUtc: toUtcIsoNoMillis(cursorMs),
      endsAtUtc: toUtcIsoNoMillis(nextMs),
      durationMinutes,
      sortOrder: i + 1,
    });
    cursorMs = nextMs;
  }

  return { sessions, totalMinutes, error: null };
}

export function validateSessionDrafts(
  drafts: GeneratedSessionDraft[],
  eventStartsAtUtc: string,
  eventEndsAtUtc: string
): string | null {
  if (drafts.length < MIN_GENERATED_SESSIONS || drafts.length > MAX_GENERATED_SESSIONS) {
    return `Session count must be between ${MIN_GENERATED_SESSIONS} and ${MAX_GENERATED_SESSIONS}.`;
  }

  const eventStartMs = Date.parse(eventStartsAtUtc);
  const eventEndMs = Date.parse(eventEndsAtUtc);
  const parsed: { title: string; startMs: number; endMs: number }[] = [];

  for (let i = 0; i < drafts.length; i++) {
    const d = drafts[i];
    const label = d.title.trim() || `Session ${i + 1}`;
    if (!d.title.trim()) {
      return `Session ${i + 1} title is required.`;
    }
    const startMs = Date.parse(d.startsAtUtc);
    const endMs = Date.parse(d.endsAtUtc);
    if (!isUtcIso(d.startsAtUtc) || !isUtcIso(d.endsAtUtc) || Number.isNaN(startMs) || Number.isNaN(endMs)) {
      return `${label}: Start and end times must be valid UTC ISO timestamps (ending with Z).`;
    }
    if (endMs <= startMs) {
      return `${label}: End time must be after start time.`;
    }
    if (startMs < eventStartMs || startMs > eventEndMs || endMs < eventStartMs || endMs > eventEndMs) {
      return `${label}: Must fall within the event time window.`;
    }
    parsed.push({ title: label, startMs, endMs });
  }

  parsed.sort((a, b) => a.startMs - b.startMs || a.endMs - b.endMs);
  for (let i = 1; i < parsed.length; i++) {
    if (parsed[i - 1].endMs > parsed[i].startMs) {
      return `Sessions '${parsed[i - 1].title}' and '${parsed[i].title}' overlap.`;
    }
  }

  return null;
}

function toUtcIsoNoMillis(epochMs: number): string {
  return new Date(epochMs).toISOString().replace(/\.\d{3}Z$/, 'Z');
}

function isUtcIso(value: string): boolean {
  return value.trim().endsWith('Z');
}
