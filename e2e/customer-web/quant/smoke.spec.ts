import { expect, test } from '../../fixtures/test';

test('quant placeholder smoke', async ({ customerPage }) => {
  await customerPage.goto('/quant');
  await expect(customerPage).toHaveURL(/\/quant/);
  await expect(customerPage.locator('app-module-placeholder')).toBeVisible();
});
