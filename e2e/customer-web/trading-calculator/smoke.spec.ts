import { expect, test } from '../../fixtures/test';
import { tradingCalculatorHost } from '../../fixtures/mocks';

test('trading-calculator module smoke', async ({ customerPage }) => {
  await customerPage.goto('/trading-calculator');
  await expect(customerPage).toHaveURL(/\/trading-calculator/);
  await expect(customerPage.locator('app-trading-calculator-page')).toBeVisible();
  const frame = customerPage.locator('iframe');
  await expect(frame).toHaveCount(1);
  await expect(frame).toHaveAttribute('src', new RegExp(tradingCalculatorHost.replaceAll('.', '\\.')));
});
