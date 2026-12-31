import { expect, test } from '../../fixtures/test';

test('events module smoke', async ({ customerPage }) => {
  await customerPage.goto('/events');
  await expect(customerPage).toHaveURL(/\/events/);
  await expect(customerPage.locator('app-events-page')).toBeVisible();
});
