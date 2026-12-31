import { expect, test } from '../../fixtures/test';

test('academy module smoke', async ({ customerPage }) => {
  await customerPage.goto('/academy');
  await expect(customerPage).toHaveURL(/\/academy/);
  await expect(customerPage.locator('app-academy-page')).toBeVisible();
});
