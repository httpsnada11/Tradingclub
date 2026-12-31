import { expect, test } from '../../fixtures/test';

test('calendar filters by impact and currency and the date strip selects a day', async ({ customerPage }) => {
  await customerPage.goto('/calendar');
  await expect(customerPage.locator('app-calendar-page')).toBeVisible();

  const rows = customerPage.locator('app-calendar-event-list .event-row');
  await expect(rows.first()).toBeVisible();
  const allCount = await rows.count();
  expect(allCount).toBeGreaterThan(1);

  await customerPage.getByRole('button', { name: 'High', exact: true }).click();
  await expect.poll(() => rows.count()).toBeLessThan(allCount);

  await customerPage.getByRole('button', { name: /EUR/ }).click();
  const eventList = customerPage.locator('app-calendar-event-list');
  await expect(eventList.getByText('ECB Deposit Rate')).toBeVisible();
  await expect(eventList.getByText('CPI m/m')).toHaveCount(0);

  const tiles = customerPage.locator('app-calendar-date-strip button.tile');
  const secondTile = tiles.nth(1);
  await secondTile.click();
  await expect(secondTile).toHaveAttribute('aria-pressed', 'true');
});
