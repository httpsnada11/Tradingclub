import { expect, test } from '../../fixtures/test';

test('strategies-scanners placeholder smoke', async ({ customerPage }) => {
  await customerPage.goto('/strategies-scanners');
  await expect(customerPage).toHaveURL(/\/strategies-scanners/);
  await expect(customerPage.locator('app-module-placeholder')).toBeVisible();
});
