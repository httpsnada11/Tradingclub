import { expect, test } from '../../fixtures/test';

test('trading-ai module smoke', async ({ customerPage }) => {
  await customerPage.goto('/trading-ai');
  await expect(customerPage).toHaveURL(/\/trading-ai/);
  await expect(customerPage.locator('app-trading-ai-page')).toBeVisible();
});
