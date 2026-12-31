import { expect, test } from '../../fixtures/test';

test('loyalty placeholder smoke', async ({ customerPage }) => {
  await customerPage.goto('/loyalty');
  await expect(customerPage).toHaveURL(/\/loyalty/);
  await expect(customerPage.locator('app-module-placeholder')).toBeVisible();
});
