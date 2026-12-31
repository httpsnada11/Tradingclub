import { expect, test } from '../../fixtures/test';

test('dashboard module smoke', async ({ customerPage }) => {
  await customerPage.goto('/dashboard');
  await expect(customerPage).toHaveURL(/\/dashboard/);
  await expect(customerPage.locator('app-dashboard-page')).toBeVisible();
});
