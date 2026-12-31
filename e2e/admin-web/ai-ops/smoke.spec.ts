import { expect, test } from '../../fixtures/test';

test('ai-ops module smoke', async ({ adminPage }) => {
  await adminPage.goto('/ai-ops');
  await expect(adminPage).toHaveURL(/\/ai-ops/);
  await expect(adminPage.locator('app-ai-ops')).toBeVisible();
});
