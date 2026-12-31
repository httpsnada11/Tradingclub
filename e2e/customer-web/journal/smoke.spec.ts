import { expect, test } from '../../fixtures/test';

test('journal module smoke', async ({ customerPage }) => {
  await customerPage.goto('/journal');
  await expect(customerPage).toHaveURL(/\/journal/);
  await expect(customerPage.locator('app-journal-page')).toBeVisible();
});
