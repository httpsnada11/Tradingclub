import { expect, test } from '../../fixtures/test';

test('settings module smoke', async ({ adminPage }) => {
  await adminPage.goto('/settings');
  await expect(adminPage).toHaveURL(/\/settings/);
  await expect(adminPage.locator('app-settings')).toBeVisible();
});
