import { expect, test } from '../../fixtures/test';

test('games placeholder smoke', async ({ customerPage }) => {
  await customerPage.goto('/games');
  await expect(customerPage).toHaveURL(/\/games/);
  await expect(customerPage.locator('app-module-placeholder')).toBeVisible();
});
