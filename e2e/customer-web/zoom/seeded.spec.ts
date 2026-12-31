import { expect, test } from '../../fixtures/test';

test('zoom shows a seeded upcoming session and its sanitized join link', async ({ customerPage }) => {
  const eventId = crypto.randomUUID();
  const sessionId = crypto.randomUUID();
  const registrationId = crypto.randomUUID();
  const startsAtUtc = new Date(Date.now() + 60 * 60 * 1000).toISOString();
  const endsAtUtc = new Date(Date.now() + 2 * 60 * 60 * 1000).toISOString();
  const title = 'E2E Zoom Briefing';
  const sessionTitle = 'E2E Zoom Session';
  const joinUrl = 'https://zoom.us/j/987654321';

  const list = {
    items: [
      {
        id: eventId,
        slug: 'e2e-zoom-briefing',
        title,
        eventType: 'webinar',
        deliveryMode: 'online',
        startsAtUtc,
        endsAtUtc,
        timezone: 'UTC',
        isRegistered: true,
        myRegistrationStatus: 'registered',
      },
    ],
    page: 1,
    pageSize: 100,
    totalCount: 1,
  };
  const detail = {
    id: eventId,
    slug: 'e2e-zoom-briefing',
    title,
    status: 'published',
    deliveryMode: 'online',
    startsAtUtc,
    endsAtUtc,
    timezone: 'UTC',
    meetingUrl: null,
    recordingEnabled: false,
    sessions: [
      {
        id: sessionId,
        eventId,
        title: sessionTitle,
        startsAtUtc,
        endsAtUtc,
        hostName: 'E2E Host',
        joinUrl,
        sortOrder: 1,
      },
    ],
    myRegistration: {
      id: registrationId,
      eventId,
      eventSessionId: sessionId,
      status: 'registered',
      attendanceStatus: 'registered',
    },
  };

  await customerPage.route('**/api/events?**', (route) => route.fulfill({ json: list }));
  await customerPage.route('**/api/events/e2e-zoom-briefing', (route) => route.fulfill({ json: detail }));

  await customerPage.goto('/zoom');
  await expect(customerPage.locator('app-zoom-page')).toBeVisible();
  await expect(customerPage.getByText(sessionTitle)).toBeVisible();
  await expect(customerPage.getByRole('link', { name: 'Join' })).toHaveAttribute('href', joinUrl);
});
