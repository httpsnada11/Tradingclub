import { Page } from '@playwright/test';
import { expect, test } from '../../fixtures/test';
import { socialTradingHost } from '../../fixtures/mocks';

const authPattern = '**/api/social-trading/auth-url*';
const socialHostPattern = `https://${socialTradingHost}/**`;
const noticeText = 'Connect your MT5 account to use Social Trading with your own account.';

const stubFrame = `<!doctype html>
<html>
  <head><title>E2E SSO stub</title></head>
  <body style="margin:0;font-family:sans-serif;background:#111827;color:#f9fafb">
    <main style="padding:24px">E2E SSO stub</main>
  </body>
</html>`;

function tokenUrl(token: string): string {
  return `https://${socialTradingHost}/external/copy-trading/sso?token=${token}&next=%2Fleaderboard`;
}

async function stubAuthUrl(page: Page, body: unknown, status = 200): Promise<void> {
  await page.route(authPattern, (route) =>
    route.fulfill({
      status,
      contentType: 'application/json',
      body: JSON.stringify(body),
    }),
  );
}

test('embeds the SSO token URL verbatim and loads the frame', async ({ customerPage }) => {
  const url = tokenUrl('e2e-verbatim');
  await stubAuthUrl(customerPage, { url });

  await customerPage.goto('/social-trading');

  const frame = customerPage.locator('iframe');
  await expect(frame).toHaveAttribute('src', url);
  await expect(frame.contentFrame().getByText('E2E embed stub')).toBeVisible();
  await expect(customerPage.locator('.social-notice')).toHaveCount(0);
});

test('requests a fresh token after a theme change', async ({ customerPage }) => {
  let calls = 0;
  await customerPage.route(authPattern, (route) => {
    calls += 1;
    return route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ url: tokenUrl(`theme-${calls}`) }),
    });
  });

  await customerPage.goto('/social-trading');
  const frame = customerPage.locator('iframe');
  await expect(frame).toHaveAttribute('src', new RegExp('token=theme-1'));

  await customerPage.locator('.theme-toggle').click();

  await expect(frame).toHaveAttribute('src', new RegExp('token=theme-2'));
});

test('requests a fresh token when Retry is pressed after the iframe times out', async ({ customerPage }) => {
  let calls = 0;
  await customerPage.route(authPattern, (route) => {
    calls += 1;
    return route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ url: tokenUrl(calls === 1 ? 'timeout-a' : 'timeout-b') }),
    });
  });

  await customerPage.unroute(socialHostPattern);
  await customerPage.route(socialHostPattern, (route) => {
    if (route.request().url().includes('token=timeout-b')) {
      return route.fulfill({ status: 200, contentType: 'text/html', body: stubFrame });
    }
    // Never fulfill the first token URL so the embed timeout surfaces the fallback.
  });

  await customerPage.goto('/social-trading');
  await expect(
    customerPage.getByText('Social trading could not load inside the app', { exact: true }),
  ).toBeVisible({ timeout: 25_000 });

  await customerPage.getByRole('button', { name: 'Retry' }).click();

  const frame = customerPage.locator('iframe');
  await expect(frame).toHaveAttribute('src', new RegExp('token=timeout-b'));
  await expect(frame.contentFrame().getByText('E2E SSO stub')).toBeVisible();
});

test('falls back to the public leaderboard and shows the notice on 503', async ({ customerPage }) => {
  await stubAuthUrl(customerPage, { error_code: 'SSO_NOT_CONFIGURED' }, 503);

  await customerPage.goto('/social-trading');

  const frame = customerPage.locator('iframe');
  await expect(frame).toHaveAttribute('src', new RegExp('external/copy-trading/leaderboard'));
  await expect(customerPage.getByText(noticeText, { exact: true })).toBeVisible();
});

test('falls back on 502 without leaving the page', async ({ customerPage }) => {
  await stubAuthUrl(customerPage, { error_code: 'B2COPY_UPSTREAM_ERROR' }, 502);

  await customerPage.goto('/social-trading');

  const frame = customerPage.locator('iframe');
  await expect(frame).toHaveAttribute('src', new RegExp('external/copy-trading/leaderboard'));
  await expect(customerPage.getByText(noticeText, { exact: true })).toBeVisible();
});

test('falls back when the auth request is slower than the client timeout', async ({ customerPage }) => {
  await customerPage.route(authPattern, async (route) => {
    await new Promise((resolve) => setTimeout(resolve, 9000));
    return route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ url: tokenUrl('too-late') }),
    });
  });

  await customerPage.goto('/social-trading');

  const frame = customerPage.locator('iframe');
  await expect(frame).toHaveAttribute('src', new RegExp('external/copy-trading/leaderboard'), {
    timeout: 20_000,
  });
});

test('NO_LINKED_MT_ACCOUNT keeps the user signed in and links to connect MT5', async ({ customerPage }) => {
  await stubAuthUrl(customerPage, { error_code: 'NO_LINKED_MT_ACCOUNT' }, 404);

  await customerPage.goto('/social-trading');

  await expect(customerPage.getByText(noticeText, { exact: true })).toBeVisible();
  const connect = customerPage.getByRole('link', { name: 'Connect MT5', exact: true });
  await expect(connect).toHaveAttribute('href', '/connect-mt5');
  await expect(customerPage.locator('iframe')).toHaveAttribute(
    'src',
    new RegExp('external/copy-trading/leaderboard'),
  );

  const token = await customerPage.evaluate(() => localStorage.getItem('xmarkets_token'));
  expect(token).toBeTruthy();
  await expect(customerPage).toHaveURL(/\/social-trading/);
});

test('an unconfigured real backend returns 503 and the page still works', async ({ customerPage }) => {
  // No stub for the auth endpoint: the E2E backend has no SocialTrading settings.
  await customerPage.goto('/social-trading');

  const frame = customerPage.locator('iframe');
  await expect(frame).toHaveAttribute('src', new RegExp('external/copy-trading/leaderboard'));
  await expect(customerPage.getByText(noticeText, { exact: true })).toBeVisible();
});
