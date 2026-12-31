import { expect, test } from '../../fixtures/test';

test('news module smoke', async ({ customerPage }) => {
  await customerPage.goto('/news');
  await expect(customerPage).toHaveURL(/\/news/);
  await expect(customerPage.locator('app-news-page')).toBeVisible();
});
