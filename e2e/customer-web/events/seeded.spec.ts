import { createPublishedOfflineEvent } from '../../fixtures/api';
import { expect, test } from '../../fixtures/test';
import { e2eEnv } from '../../support/env';

test('events lists and opens a published event with its session', async ({ customerPage, adminSession }) => {
  const seeded = await createPublishedOfflineEvent(customerPage.request, e2eEnv.adminUrl, adminSession.token);

  await customerPage.goto('/events');
  const card = customerPage.getByRole('button', { name: new RegExp(seeded.title) });
  await expect(card).toBeVisible();
  await card.click();

  await expect(customerPage.getByRole('heading', { name: seeded.title })).toBeVisible();
  await expect(customerPage.getByText(seeded.sessionTitle)).toBeVisible();
});
