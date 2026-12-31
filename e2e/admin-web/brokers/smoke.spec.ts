import { expect, test } from '../../fixtures/test';

test('brokers module smoke', async ({ adminPage }) => {
  await adminPage.goto('/brokers');
  await expect(adminPage).toHaveURL(/\/brokers/);
  await expect(adminPage.locator('app-brokers')).toBeVisible();
});
