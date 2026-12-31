import { registerCustomer } from '../../fixtures/auth';
import { customerPassword, uniqueEmail } from '../../fixtures/data';
import { expect, test } from '../../fixtures/test';

test('customer signs in through the UI and stores the session', async ({ page, request, baseURL }) => {
  const email = uniqueEmail('login');
  await registerCustomer(request, baseURL!, email, customerPassword);

  await page.goto('/login');
  await page.getByPlaceholder('demo@xmpclub.ai').fill(email);
  await page.getByPlaceholder('Password').fill(customerPassword);
  await page.locator('form').getByRole('button', { name: 'Sign in' }).click();

  await expect(page.locator('app-dashboard-page')).toBeVisible();
  await expect(page).toHaveURL(/\/dashboard/);
  const stored = await page.evaluate(() => ({
    token: localStorage.getItem('xmarkets_token'),
    user: localStorage.getItem('xmarkets_user'),
  }));
  expect(stored.token).toBeTruthy();
  expect(stored.user).toBeTruthy();
});
