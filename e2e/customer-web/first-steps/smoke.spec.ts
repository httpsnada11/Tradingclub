import { expect, test } from '../../fixtures/test';

test('first-steps module smoke', async ({ customerPage }) => {
  await customerPage.goto('/first-steps');
  await expect(customerPage).toHaveURL(/\/first-steps/);
  await expect(customerPage.locator('app-first-steps-page')).toBeVisible();
});
