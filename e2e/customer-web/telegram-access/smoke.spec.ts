import { expect, test } from '../../fixtures/test';

test('telegram-access placeholder smoke', async ({ customerPage }) => {
  await customerPage.goto('/telegram-access');
  await expect(customerPage).toHaveURL(/\/telegram-access/);
  await expect(customerPage.locator('app-module-placeholder')).toBeVisible();
});
