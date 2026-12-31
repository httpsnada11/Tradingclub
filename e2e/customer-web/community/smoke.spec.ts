import { expect, test } from '../../fixtures/test';

test('community placeholder smoke', async ({ customerPage }) => {
  await customerPage.goto('/community');
  await expect(customerPage).toHaveURL(/\/community/);
  await expect(customerPage.locator('app-module-placeholder')).toBeVisible();
});
