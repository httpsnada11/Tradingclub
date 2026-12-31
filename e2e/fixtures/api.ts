import { APIRequestContext } from '@playwright/test';
import { uniqueSlug } from './data';

export interface SeededEvent {
  id: string;
  slug: string;
  title: string;
  sessionTitle: string;
  sessionId: string;
}

export async function createPublishedOfflineEvent(
  request: APIRequestContext,
  baseURL: string,
  adminToken: string,
  overrides: { title?: string; sessionTitle?: string } = {},
): Promise<SeededEvent> {
  const headers = { Authorization: `Bearer ${adminToken}` };
  const slug = uniqueSlug('e2e-event');
  const title = overrides.title ?? `E2E Event ${slug}`;
  const sessionTitle = overrides.sessionTitle ?? `E2E Session ${slug}`;
  const starts = new Date(Date.now() + 24 * 60 * 60 * 1000);
  const eventEnds = new Date(starts.getTime() + 2 * 60 * 60 * 1000);
  const sessionStarts = new Date(starts.getTime() + 30 * 60 * 1000);
  const sessionEnds = new Date(starts.getTime() + 90 * 60 * 1000);
  const iso = (date: Date) => date.toISOString();

  const created = await request.post(`${baseURL}/api/admin/events`, {
    headers,
    data: {
      slug,
      title,
      description: 'E2E seeded event',
      eventType: 'webinar',
      deliveryMode: 'offline',
      startsAtUtc: iso(starts),
      endsAtUtc: iso(eventEnds),
      timezone: 'UTC',
      location: 'E2E Room',
      capacity: 25,
      recordingEnabled: false,
    },
  });
  if (!created.ok()) throw new Error(`Create event failed: ${created.status()} ${await created.text()}`);
  const event = (await created.json()) as { id: string };

  const session = await request.post(`${baseURL}/api/admin/events/${event.id}/sessions`, {
    headers,
    data: {
      title: sessionTitle,
      startsAtUtc: iso(sessionStarts),
      endsAtUtc: iso(sessionEnds),
      hostName: 'E2E Host',
      joinUrl: 'https://zoom.us/j/123456789',
      sortOrder: 1,
    },
  });
  if (!session.ok()) throw new Error(`Create session failed: ${session.status()} ${await session.text()}`);
  const sessionBody = (await session.json()) as { id: string };

  const published = await request.post(`${baseURL}/api/admin/events/${event.id}/publish`, {
    headers,
    data: {},
  });
  if (!published.ok()) throw new Error(`Publish event failed: ${published.status()} ${await published.text()}`);

  return { id: event.id, slug, title, sessionTitle, sessionId: sessionBody.id };
}
