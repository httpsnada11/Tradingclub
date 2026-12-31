import { Page } from '@playwright/test';

export const tradingCalculatorHost = 'calc.tradequo.com';
export const socialTradingHost = 'copy.mymaamarkets.com';

const stubFrame = `<!doctype html>
<html>
  <head><title>E2E embed stub</title></head>
  <body style="margin:0;font-family:sans-serif;background:#111827;color:#f9fafb">
    <main style="padding:24px">E2E embed stub</main>
  </body>
</html>`;

export async function mockThirdPartyEmbeds(page: Page): Promise<void> {
  await page.route(`https://${tradingCalculatorHost}/**`, (route) =>
    route.fulfill({ status: 200, contentType: 'text/html', body: stubFrame }),
  );
  await page.route(`https://${socialTradingHost}/**`, (route) =>
    route.fulfill({ status: 200, contentType: 'text/html', body: stubFrame }),
  );
}

export async function mockAi(page: Page): Promise<void> {
  await page.route('**/api/ai/**', (route) =>
    route.fulfill({ status: 200, contentType: 'application/json', body: '{}' }),
  );
}

export async function mockExternalProviders(page: Page): Promise<void> {
  await mockThirdPartyEmbeds(page);
  await mockAi(page);
}
