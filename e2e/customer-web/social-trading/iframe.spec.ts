import { expect, test } from '../../fixtures/test';
import { socialTradingHost } from '../../fixtures/mocks';

test('social trading iframe points at B2COPY', async ({ customerPage }) => {
  await customerPage.goto('/social-trading');
  await expect(customerPage.locator('app-social-trading-page')).toBeVisible();
  const frame = customerPage.locator('iframe');
  await expect(frame).toHaveCount(1);
  await expect(frame).toHaveAttribute('src', new RegExp(socialTradingHost.replaceAll('.', '\\.')));
});

test('social trading shows the not-loading fallback', async ({ customerPage }) => {
  const pattern = `https://${socialTradingHost}/**`;
  await customerPage.unroute(pattern);
  await customerPage.route(pattern, () => {
    // Intentionally never fulfill: the embed timeout must surface the fallback.
  });

  await customerPage.goto('/social-trading');
  await expect(customerPage.getByText('Social trading could not load inside the app', { exact: true })).toBeVisible({ timeout: 20_000 });
  await expect(customerPage.getByRole('button', { name: 'Retry' })).toBeVisible();
});
