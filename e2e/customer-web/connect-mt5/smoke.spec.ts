import { expect, test } from '../../fixtures/test';

test('connect-mt5 route smoke', async ({ customerPage }) => {
  await customerPage.goto('/connect-mt5');
  await expect(customerPage).toHaveURL(/\/connect-mt5/);
  await expect(customerPage.locator('app-connect-mt5-page')).toBeVisible();
});
