import { expect, test } from '../../fixtures/test';

test('loyalty-ib module smoke', async ({ adminPage }) => {
  await adminPage.goto('/loyalty-ib');
  await expect(adminPage).toHaveURL(/\/loyalty-ib/);
  await expect(adminPage.locator('app-loyalty-ib')).toBeVisible();
});
