import { expect, test } from '../../fixtures/test';

test('calendar module smoke', async ({ customerPage }) => {
  await customerPage.goto('/calendar');
  await expect(customerPage).toHaveURL(/\/calendar/);
  await expect(customerPage.locator('app-calendar-page')).toBeVisible();
});
