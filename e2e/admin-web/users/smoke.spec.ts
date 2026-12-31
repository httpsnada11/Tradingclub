import { expect, test } from '../../fixtures/test';

test('users module smoke', async ({ adminPage }) => {
  await adminPage.goto('/users');
  await expect(adminPage).toHaveURL(/\/users/);
  await expect(adminPage.locator('app-users')).toBeVisible();
});
