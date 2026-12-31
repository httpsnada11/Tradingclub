import { expect, test } from '../../fixtures/test';

test('public certificate verify route smoke', async ({ page }) => {
  await page.goto('/verify/unknown-code');
  await expect(page).toHaveURL(/\/verify\/unknown-code/);
  await expect(page.locator('app-academy-certificate-verify')).toBeVisible();
  await expect(page.getByText('Certificate not found')).toBeVisible();
});
