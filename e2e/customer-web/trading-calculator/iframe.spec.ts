import { expect, test } from '../../fixtures/test';
import { tradingCalculatorHost } from '../../fixtures/mocks';

test('trading calculator iframe points at TradeQuo', async ({ customerPage }) => {
  await customerPage.goto('/trading-calculator');
  await expect(customerPage.locator('app-trading-calculator-page')).toBeVisible();
  const frame = customerPage.locator('iframe');
  await expect(frame).toHaveCount(1);
  await expect(frame).toHaveAttribute('src', new RegExp(tradingCalculatorHost.replaceAll('.', '\\.')));
});

test('trading calculator shows the not-loading fallback', async ({ customerPage }) => {
  const pattern = `https://${tradingCalculatorHost}/**`;
  await customerPage.unroute(pattern);
  await customerPage.route(pattern, () => {
    // Intentionally never fulfill: the embed timeout must surface the fallback.
  });

  await customerPage.goto('/trading-calculator');
  await expect(customerPage.getByText('The calculator could not load inside the app', { exact: true })).toBeVisible({ timeout: 12_000 });
  await expect(customerPage.getByRole('button', { name: 'Retry' })).toBeVisible();
});
