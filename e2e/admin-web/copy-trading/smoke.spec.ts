import { expect, test } from '../../fixtures/test';

test('copy-trading module smoke', async ({ adminPage }) => {
  await adminPage.goto('/copy-trading');
  await expect(adminPage).toHaveURL(/\/copy-trading/);
  await expect(adminPage.locator('app-copy-trading')).toBeVisible();
});
