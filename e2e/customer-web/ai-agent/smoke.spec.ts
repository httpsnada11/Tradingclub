import { expect, test } from '../../fixtures/test';

test('ai-agent placeholder smoke', async ({ customerPage }) => {
  await customerPage.goto('/ai-agent');
  await expect(customerPage).toHaveURL(/\/ai-agent/);
  await expect(customerPage.locator('app-module-placeholder')).toBeVisible();
});
