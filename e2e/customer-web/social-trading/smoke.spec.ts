import { expect, test } from '../../fixtures/test';
import { socialTradingHost } from '../../fixtures/mocks';

test('social-trading module smoke', async ({ customerPage }) => {
  await customerPage.goto('/social-trading');
  await expect(customerPage).toHaveURL(/\/social-trading/);
  await expect(customerPage.locator('app-social-trading-page')).toBeVisible();
  const frame = customerPage.locator('iframe');
  await expect(frame).toHaveCount(1);
  await expect(frame).toHaveAttribute('src', new RegExp(socialTradingHost.replaceAll('.', '\\.')));
});
