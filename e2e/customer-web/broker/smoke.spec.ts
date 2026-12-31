import { expect, test } from '../../fixtures/test';

test('broker module smoke', async ({ customerPage }) => {
  await customerPage.goto('/broker');
  await expect(customerPage).toHaveURL(/\/broker/);
  await expect(customerPage.locator('app-broker-page')).toBeVisible();
});
