import { expect, test } from '../../fixtures/test';

test('optimus-prime placeholder smoke', async ({ customerPage }) => {
  await customerPage.goto('/optimus-prime');
  await expect(customerPage).toHaveURL(/\/optimus-prime/);
  await expect(customerPage.locator('app-module-placeholder')).toBeVisible();
});
