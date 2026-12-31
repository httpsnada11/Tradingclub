import { expect, test } from '../../fixtures/test';

test('market-analysis placeholder smoke', async ({ customerPage }) => {
  await customerPage.goto('/market-analysis');
  await expect(customerPage).toHaveURL(/\/market-analysis/);
  await expect(customerPage.locator('app-module-placeholder')).toBeVisible();
});
