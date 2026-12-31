import { e2eEnv } from '../../support/env';
import { expect, test } from '../../fixtures/test';

test('admin signs in through the UI and stores the session', async ({ page }) => {
  await page.goto('/login');
  await page.getByPlaceholder('demo@xmpclub.ai').fill(e2eEnv.adminEmail);
  await page.getByPlaceholder('Password').fill(e2eEnv.adminPassword);
  await page.locator('form').getByRole('button', { name: 'Sign in' }).click();

  await expect(page.locator('app-overview')).toBeVisible();
  const stored = await page.evaluate(() => ({
    token: localStorage.getItem('xmarkets_token'),
    user: localStorage.getItem('xmarkets_user'),
  }));
  expect(stored.token).toBeTruthy();
  expect(stored.user).toBeTruthy();
});
