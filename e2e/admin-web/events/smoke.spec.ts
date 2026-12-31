import { expect, test } from '../../fixtures/test';

test('events module smoke', async ({ adminPage }) => {
  await adminPage.goto('/events');
  await expect(adminPage).toHaveURL(/\/events/);
  await expect(adminPage.locator('app-events')).toBeVisible();
});
