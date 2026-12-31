import { expect, test } from '../../fixtures/test';

test('ib-desk placeholder smoke', async ({ customerPage }) => {
  await customerPage.goto('/ib-desk');
  await expect(customerPage).toHaveURL(/\/ib-desk/);
  await expect(customerPage.locator('app-module-placeholder')).toBeVisible();
});
