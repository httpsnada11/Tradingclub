import { expect, test } from '../../fixtures/test';

test('news search narrows results and a saved item persists after reload', async ({ customerPage }) => {
  const headline = 'Bitcoin tests resistance as volume builds #1';
  await customerPage.goto('/news');
  await expect(customerPage.locator('app-news-page')).toBeVisible();
  await expect(customerPage.getByRole('link', { name: 'EUR/USD holds range as traders weigh rate path #1', exact: true })).toBeVisible();

  const search = customerPage.getByLabel('Search news, tickers...');
  await search.fill(headline);
  const card = customerPage
    .locator('article.news-card')
    .filter({ has: customerPage.getByRole('link', { name: headline, exact: true }) });
  await expect(card).toBeVisible();
  await expect(customerPage.getByText('4 results')).toBeVisible();

  const saved = customerPage.waitForResponse(
    (response) => response.request().method() === 'PUT' && response.url().includes('/api/news/saved/'),
  );
  await card.getByRole('button', { name: 'Save', exact: true }).click();
  expect((await saved).status()).toBe(204);
  await expect(card.getByRole('button', { name: 'Saved', exact: true })).toBeVisible();

  await customerPage.reload();
  await expect(customerPage.locator('app-news-page')).toBeVisible();
  await customerPage.getByRole('tab', { name: 'Saved' }).click();
  await expect(customerPage.getByRole('link', { name: headline, exact: true })).toBeVisible();
});
