import { expect, test } from '../../fixtures/test';

test('zoom module smoke', async ({ customerPage }) => {
  await customerPage.goto('/zoom');
  await expect(customerPage).toHaveURL(/\/zoom/);
  await expect(customerPage.locator('app-zoom-page')).toBeVisible();
});
