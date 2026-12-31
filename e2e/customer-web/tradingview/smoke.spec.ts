import { expect, test } from '../../fixtures/test';

test('tradingview placeholder smoke', async ({ customerPage }) => {
  await customerPage.goto('/tradingview');
  await expect(customerPage).toHaveURL(/\/tradingview/);
  await expect(customerPage.locator('app-module-placeholder')).toBeVisible();
});
