import { expect, test } from '../../fixtures/test';

test('signals module smoke', async ({ adminPage }) => {
  await adminPage.goto('/signals');
  await expect(adminPage).toHaveURL(/\/signals/);
  await expect(adminPage.locator('app-signals')).toBeVisible();
});
