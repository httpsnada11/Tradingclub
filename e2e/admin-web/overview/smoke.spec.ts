import { expect, test } from '../../fixtures/test';

test('overview module smoke', async ({ adminPage }) => {
  await adminPage.goto('/');
  await expect(adminPage.locator('app-overview')).toBeVisible();
});
